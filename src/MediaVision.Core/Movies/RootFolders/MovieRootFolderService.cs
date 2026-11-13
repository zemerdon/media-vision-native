using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MediaVision.Common;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.Movies.Collections;
using MediaVision.Core.RootFolders;
using NLog;

namespace MediaVision.Core.Movies.RootFolders
{
    public interface IMovieRootFolderService
    {
        List<MovieRootFolder> All();

        // Lightweight, manager-owned root paths for catalogue projection.
        // Never call GetDetails: it checks mounts and enumerates unmapped folders.
        IReadOnlyDictionary<int, string> GetPaths();
        MovieRootFolder Add(MovieRootFolder rootFolder);
        MovieRootFolder Get(int id);
        bool Exists(int id);
        void Remove(int id);
        string GetBestRootFolderPath(string path);
    }

    public class MovieRootFolderService : IMovieRootFolderService
    {
        private const int MaximumMovieFilesToInspect = 32;

        private static readonly HashSet<string> SupportedMovieExtensions = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase)
        {
            ".mkv", ".mp4", ".avi", ".m4v", ".mov", ".wmv",
            ".ts", ".m2ts", ".mpg", ".mpeg", ".vob"
        };

        private static readonly Regex ExplicitMovieYear = new Regex(
            @"(?<!\d)(?:18|19|20)\d{2}(?!\d)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        // Only immediate filenames are inspected; never open movie file content.
        // A unique media filename's pre-year title can veto an unsupported
        // automatic identity, but it never selects a different one.
        private (int? Year, string Title) GetFileNameEvidence(string folder)
        {
            try
            {
                var files = _diskProvider.GetFiles(folder, false)?
                    .Take(MaximumMovieFilesToInspect + 1).ToList();
                if (files == null || files.Count > MaximumMovieFilesToInspect)
                {
                    return (null, null);
                }

                var years = new HashSet<int>();
                var videoCount = 0;
                string uniqueTitle = null;
                foreach (var path in files)
                {
                    if (!SupportedMovieExtensions.Contains(Path.GetExtension(path)))
                    {
                        continue;
                    }

                    videoCount++;
                    var name = Path.GetFileNameWithoutExtension(path);
                    var matches = ExplicitMovieYear.Matches(name)
                        .Cast<Match>()
                        .Where(match => int.Parse(match.Value) <= DateTime.UtcNow.Year + 2)
                        .ToArray();
                    if (matches.Length != 1)
                    {
                        return (null, null);
                    }

                    years.Add(int.Parse(matches[0].Value));
                    if (years.Count > 1)
                    {
                        return (null, null);
                    }

                    if (videoCount == 1 && matches[0].Index > 0)
                    {
                        uniqueTitle = name.Substring(0, matches[0].Index)
                            .Trim(' ', '.', '_', '-');
                        if (uniqueTitle.Length > 150)
                        {
                            uniqueTitle = null;
                        }
                    }
                    else
                    {
                        uniqueTitle = null;
                    }
                }

                return videoCount > 0 && years.Count == 1
                    ? (years.Single(), videoCount == 1 && !string.IsNullOrWhiteSpace(uniqueTitle) ? uniqueTitle : null)
                    : (null, null);
            }
            catch (Exception ex) when (ex is IOException ||
                                       ex is UnauthorizedAccessException ||
                                       ex is ArgumentException)
            {
                _logger.Debug(ex, "Unable to inspect read-only Movie filename evidence");
                return (null, null);
            }
        }

        private readonly IMovieRootFolderRepository _repository;
        private readonly IMovieRepository _movieRepository;
        private readonly IMovieCollectionRepository _collectionRepository;
        private readonly IDiskProvider _diskProvider;
        private readonly Logger _logger;

        public MovieRootFolderService(
            IMovieRootFolderRepository repository,
            IMovieRepository movieRepository,
            IMovieCollectionRepository collectionRepository,
            IDiskProvider diskProvider,
            Logger logger)
        {
            _repository = repository;
            _movieRepository = movieRepository;
            _collectionRepository = collectionRepository;
            _diskProvider = diskProvider;
            _logger = logger;
        }

        private static readonly HashSet<string> SpecialFolders = new HashSet<string>
        {
            "$recycle.bin",
            "system volume information",
            "recycler",
            "lost+found",
            ".appledb",
            ".appledesktop",
            ".appledouble",
            "@eadir",
            ".grab"
        };

        public List<MovieRootFolder> All()
        {
            return _repository.All()
                .Select(GetDetails)
                .ToList();
        }

        public IReadOnlyDictionary<int, string> GetPaths()
        {
            // Root folder IDs and paths are stored in the Movies manager's
            // own repository. Catalogue GETs must not stat network volumes
            // or scan every root's children once per movie.
            return _repository.All()
                .Where(root => root != null && root.Id > 0)
                .ToDictionary(root => root.Id, root => root.Path);
        }

        public MovieRootFolder Add(MovieRootFolder rootFolder)
        {
            if (rootFolder == null ||
                rootFolder.Path.IsNullOrWhiteSpace() ||
                !Path.IsPathRooted(rootFolder.Path))
            {
                throw new ArgumentException("Invalid Movie root folder path", nameof(rootFolder));
            }

            rootFolder.Path = rootFolder.Path.GetCleanPath();

            if (!_diskProvider.FolderExists(rootFolder.Path))
            {
                throw new DirectoryNotFoundException("Can't add Movie root folder that doesn't exist.");
            }

            if (!_diskProvider.FolderWritable(rootFolder.Path))
            {
                throw new UnauthorizedAccessException($"Movie root folder path '{rootFolder.Path}' is not writable by user '{Environment.UserName}'");
            }

            if (_repository.All().Any(existing => existing.Path.PathEquals(rootFolder.Path)))
            {
                throw new InvalidOperationException("Movie root folder already exists.");
            }

            _repository.Insert(rootFolder);
            return GetDetails(rootFolder);
        }

        public MovieRootFolder Get(int id)
        {
            return GetDetails(_repository.Get(id));
        }

        public bool Exists(int id)
        {
            return _repository.Find(id) != null;
        }

        public void Remove(int id)
        {
            if (_movieRepository.All().Any(movie => movie.RootFolderId == id) ||
                _collectionRepository.All().Any(collection => collection.RootFolderId == id))
            {
                throw new InvalidOperationException("Movie root folder is assigned to one or more Movies or Movie collections.");
            }

            _repository.Delete(id);
        }

        public string GetBestRootFolderPath(string path)
        {
            if (path.IsNullOrWhiteSpace())
            {
                return null;
            }

            var possibleRootFolder = _repository.All()
                .Where(rootFolder => rootFolder.Path.IsParentPath(path))
                .MaxBy(rootFolder => rootFolder.Path.Length);

            return possibleRootFolder?.Path.GetCleanPath();
        }

        private MovieRootFolder GetDetails(MovieRootFolder rootFolder)
        {
            if (rootFolder == null)
            {
                return null;
            }

            rootFolder.Accessible = _diskProvider.FolderExists(rootFolder.Path);
            rootFolder.UnmappedFolders = new List<UnmappedFolder>();

            if (rootFolder.Accessible)
            {
                rootFolder.IsEmpty = _diskProvider.FolderEmpty(rootFolder.Path);
                rootFolder.FreeSpace = _diskProvider.GetAvailableSpace(rootFolder.Path);
                rootFolder.TotalSpace = _diskProvider.GetTotalSize(rootFolder.Path);
                rootFolder.UnmappedFolders = GetUnmappedFolders(rootFolder.Path);
            }

            return rootFolder;
        }

        private List<UnmappedFolder> GetUnmappedFolders(string path)
        {
            try
            {
                var moviePaths = _movieRepository.All()
                    .Where(movie => movie.Path.IsNotNullOrWhiteSpace())
                    .Select(movie => movie.Path)
                    .ToList();

                var folders = _diskProvider.GetDirectories(path)
                    .Except(moviePaths, PathEqualityComparer.Instance)
                    .Where(folder => !SpecialFolders.Contains(new DirectoryInfo(folder).Name.ToLowerInvariant()))
                    .Select(folder =>
                    {
                        var directory = new DirectoryInfo(folder.Normalize());
                        var evidence = GetFileNameEvidence(directory.FullName);
                        return new UnmappedFolder
                        {
                            Name = directory.Name,
                            Path = directory.FullName,
                            RelativePath = path.GetRelativePath(directory.FullName),
                            MediaFileNameYear = evidence.Year,
                            MediaFileNameTitle = evidence.Title
                        };
                    })
                    .OrderBy(folder => folder.Name, StringComparer.InvariantCultureIgnoreCase)
                    .ToList();

                _logger.Debug("{0} unmapped Movie folders detected under {1}.", folders.Count, path);
                return folders;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Unable to get unmapped Movie folders for root {0}", path);
                return new List<UnmappedFolder>();
            }
        }
    }
}
