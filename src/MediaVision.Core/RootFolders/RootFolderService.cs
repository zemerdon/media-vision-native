using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MediaVision.Common;
using MediaVision.Common.Cache;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.Organizer;
using MediaVision.Core.Tv;
using NLog;

namespace MediaVision.Core.RootFolders
{
    public interface IRootFolderService
    {
        List<RootFolder> All();
        List<RootFolder> AllWithUnmappedFolders();
        RootFolder Add(RootFolder rootDir);
        void Remove(int id);
        RootFolder Get(int id, bool timeout);
        string GetBestRootFolderPath(string path);
    }

    public class RootFolderService : IRootFolderService
    {
        private const int MaxSeasonDirectoriesToInspect = 128;

        // Scan immediate child directory names and bounded episode filenames only.
        // Real collections often prefix season folders with the show title:
        // "Show Title S05", "Show.Title.S05", or "Show - Season 05".
        // Require an entire season-directory shape so S05E01 and arbitrary
        // similarly named folders are never converted into season evidence.
        private readonly IRootFolderRepository _rootFolderRepository;
        private readonly IDiskProvider _diskProvider;
        private readonly ISeriesRepository _seriesRepository;
        private readonly INamingConfigService _namingConfigService;
        private readonly Logger _logger;

        private readonly ICached<string> _cache;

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

        public RootFolderService(IRootFolderRepository rootFolderRepository,
                                 IDiskProvider diskProvider,
                                 ISeriesRepository seriesRepository,
                                 INamingConfigService namingConfigService,
                                 ICacheManager cacheManager,
                                 Logger logger)
        {
            _rootFolderRepository = rootFolderRepository;
            _diskProvider = diskProvider;
            _seriesRepository = seriesRepository;
            _namingConfigService = namingConfigService;
            _logger = logger;

            _cache = cacheManager.GetCache<string>(GetType());
        }

        public List<RootFolder> All()
        {
            var rootFolders = _rootFolderRepository.All().ToList();

            return rootFolders;
        }

        public List<RootFolder> AllWithUnmappedFolders()
        {
            var rootFolders = _rootFolderRepository.All().ToList();
            var seriesPaths = _seriesRepository.AllSeriesPaths();

            rootFolders.ForEach(folder =>
            {
                try
                {
                    if (folder.Path.IsPathValid(PathValidationType.CurrentOs))
                    {
                        GetDetails(folder, seriesPaths, true);
                    }
                }

                // We don't want an exception to prevent the root folders from loading in the UI, so they can still be deleted
                catch (Exception ex)
                {
                    _logger.Error(ex, "Unable to get free space and unmapped folders for root folder {0}", folder.Path);
                    folder.UnmappedFolders = new List<UnmappedFolder>();
                }
            });

            return rootFolders;
        }

        public RootFolder Add(RootFolder rootFolder)
        {
            var all = All();

            if (string.IsNullOrWhiteSpace(rootFolder.Path) || !Path.IsPathRooted(rootFolder.Path))
            {
                throw new ArgumentException("Invalid path");
            }

            if (!_diskProvider.FolderExists(rootFolder.Path))
            {
                throw new DirectoryNotFoundException("Can't add root directory that doesn't exist.");
            }

            if (all.Exists(r => r.Path.PathEquals(rootFolder.Path)))
            {
                throw new InvalidOperationException("Recent directory already exists.");
            }

            if (!_diskProvider.FolderWritable(rootFolder.Path))
            {
                throw new UnauthorizedAccessException($"Root folder path '{rootFolder.Path}' is not writable by user '{Environment.UserName}'");
            }

            _rootFolderRepository.Insert(rootFolder);
            var seriesPaths = _seriesRepository.AllSeriesPaths();

            GetDetails(rootFolder, seriesPaths, true);
            _cache.Clear();

            return rootFolder;
        }

        public void Remove(int id)
        {
            _rootFolderRepository.Delete(id);
            _cache.Clear();
        }

        private SeriesSeasonDirectoryEvidence GetObservedSeasonEvidence(string folderPath)
        {
            try
            {
                // Bounded immediate-child directory listing. Never open media files.
                var directories = _diskProvider.GetDirectories(folderPath);
                if (directories == null)
                {
                    return new SeriesSeasonDirectoryEvidence();
                }

                var childDirectories = directories.Take(MaxSeasonDirectoriesToInspect + 1).ToList();
                if (childDirectories.Count > MaxSeasonDirectoriesToInspect)
                {
                    // Unknown is safer than a partial year or season inventory.
                    return new SeriesSeasonDirectoryEvidence();
                }

                var names = childDirectories.Select(directory => Path.GetFileName(
                    directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
                var parentName = Path.GetFileName(folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                var evidence = SeriesSeasonDirectoryEvidence.FromNames(parentName, names);

                // Only a single dated season label needs additional physical
                // support. Inspect at most one matching season directory.
                if (evidence.SeasonFolderYearLabelCount == 1 &&
                    evidence.SeasonFolderYear.HasValue &&
                    !evidence.SeasonFolderTitleConflict &&
                    !evidence.SeasonFolderYearConflict)
                {
                    foreach (var directory in childDirectories)
                    {
                        var childName = Path.GetFileName(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                        var child = SeriesSeasonDirectoryEvidence.FromNames(parentName, new[] { childName });
                        if (child.SeasonFolderYear == evidence.SeasonFolderYear &&
                            child.SeasonFolderYearLabelCount == 1)
                        {
                            evidence.SeasonFolderEpisodeLabelCount =
                                SeriesSeasonDirectoryEvidence.CountMatchingEpisodeLabels(
                                    parentName,
                                    childName,
                                    _diskProvider.GetFiles(directory, false),
                                    evidence.SeasonFolderYear.Value);
                            break;
                        }
                    }
                }

                return evidence;
            }
            catch (Exception ex) when (ex is IOException ||
                                       ex is UnauthorizedAccessException ||
                                       ex is ArgumentException)
            {
                _logger.Debug(ex, "Unable to inspect season directory names");
                return new SeriesSeasonDirectoryEvidence();
            }
        }

        private List<UnmappedFolder> GetUnmappedFolders(string path, Dictionary<int, string> seriesPaths)
        {
            _logger.Debug("Generating list of unmapped folders");

            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException("Invalid path provided", nameof(path));
            }

            var results = new List<UnmappedFolder>();

            if (!_diskProvider.FolderExists(path))
            {
                _logger.Debug("Path supplied does not exist: {0}", path);
                return results;
            }

            var subFolderDepth = _namingConfigService.GetConfig().SeriesFolderFormat.Count(f => f == Path.DirectorySeparatorChar);
            var possibleSeriesFolders = _diskProvider.GetDirectories(path).ToList();

            if (subFolderDepth > 0)
            {
                for (var i = 0; i < subFolderDepth; i++)
                {
                    possibleSeriesFolders = possibleSeriesFolders.SelectMany(_diskProvider.GetDirectories).ToList();
                }
            }

            var unmappedFolders = possibleSeriesFolders.Except(seriesPaths.Select(s => s.Value), PathEqualityComparer.Instance).ToList();

            foreach (var unmappedFolder in unmappedFolders)
            {
                var di = new DirectoryInfo(unmappedFolder.Normalize());
                var seasonEvidence = GetObservedSeasonEvidence(di.FullName);
                results.Add(new UnmappedFolder
                {
                    Name = di.Name,
                    Path = di.FullName,
                    RelativePath = path.GetRelativePath(di.FullName),
                    SeasonNumbers = seasonEvidence.SeasonNumbers,
                    SeasonFolderYear = seasonEvidence.SeasonFolderYear,
                    SeasonFolderYearLabelCount = seasonEvidence.SeasonFolderYearLabelCount,
                    SeasonFolderEpisodeLabelCount = seasonEvidence.SeasonFolderEpisodeLabelCount,
                    SeasonFolderYearConflict = seasonEvidence.SeasonFolderYearConflict,
                    SeasonFolderTitleConflict = seasonEvidence.SeasonFolderTitleConflict,
                    SeasonFolderTitleHints = seasonEvidence.SeasonFolderTitleHints,
                    SeasonFolderIdentityLabels = seasonEvidence.SeasonFolderIdentityLabels,
                    SeasonFolderIdentityDatedSeasonCount = seasonEvidence.SeasonFolderIdentityDatedSeasonCount
                });
            }

            var setToRemove = SpecialFolders;
            results.RemoveAll(x => setToRemove.Contains(new DirectoryInfo(x.Path.ToLowerInvariant()).Name));

            _logger.Debug("{0} unmapped folders detected.", results.Count);
            return results.OrderBy(u => u.Name, StringComparer.InvariantCultureIgnoreCase).ToList();
        }

        public RootFolder Get(int id, bool timeout)
        {
            var rootFolder = _rootFolderRepository.Get(id);
            var seriesPaths = _seriesRepository.AllSeriesPaths();

            GetDetails(rootFolder, seriesPaths, timeout);

            return rootFolder;
        }

        public string GetBestRootFolderPath(string path)
        {
            return _cache.Get(path, () => GetBestRootFolderPathInternal(path), TimeSpan.FromDays(1));
        }

        private void GetDetails(RootFolder rootFolder, Dictionary<int, string> seriesPaths, bool timeout)
        {
            Task.Run(() =>
            {
                if (_diskProvider.FolderExists(rootFolder.Path))
                {
                    rootFolder.Accessible = true;
                    rootFolder.IsEmpty = _diskProvider.FolderEmpty(rootFolder.Path);
                    rootFolder.FreeSpace = _diskProvider.GetAvailableSpace(rootFolder.Path);
                    rootFolder.TotalSpace = _diskProvider.GetTotalSize(rootFolder.Path);
                    rootFolder.UnmappedFolders = GetUnmappedFolders(rootFolder.Path, seriesPaths);
                }
            }).Wait(timeout ? 5000 : -1);
        }

        private string GetBestRootFolderPathInternal(string path)
        {
            var possibleRootFolder = All().Where(r => r.Path.IsParentPath(path)).MaxBy(r => r.Path.Length);

            if (possibleRootFolder == null)
            {
                var osPath = new OsPath(path);

                return osPath.Directory.ToString().GetCleanPath();
            }

            return possibleRootFolder.Path.GetCleanPath();
        }
    }
}
