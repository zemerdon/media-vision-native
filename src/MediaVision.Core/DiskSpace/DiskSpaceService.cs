using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Core.Movies.RootFolders;
using MediaVision.Core.RootFolders;
using NLog;

namespace MediaVision.Core.DiskSpace
{
    public interface IDiskSpaceService
    {
        List<DiskSpace> GetFreeSpace();
    }

    public class DiskSpaceService : IDiskSpaceService
    {
        private readonly IRootFolderService _rootFolderService;
        private readonly IMovieRootFolderService _movieRootFolderService;
        private readonly IDiskProvider _diskProvider;
        private readonly Logger _logger;

        private static readonly Regex _regexSpecialDrive = new Regex(
            @"^/var/lib/(docker|rancher|kubelet)(/|$)|^/(boot|etc)(/|$)|^/run/secrets(/|$)|^/media/(series|movies)(/|$)|/docker(/var)?/aufs(/|$)|/\.timemachine",
            RegexOptions.Compiled);

        public DiskSpaceService(
            IRootFolderService rootFolderService,
            IMovieRootFolderService movieRootFolderService,
            IDiskProvider diskProvider,
            Logger logger)
        {
            _rootFolderService = rootFolderService;
            _movieRootFolderService = movieRootFolderService;
            _diskProvider = diskProvider;
            _logger = logger;
        }

        public List<DiskSpace> GetFreeSpace()
        {
            var importantRootFolders = GetConfiguredRootPaths().Distinct().ToList();

            var optionalRootFolders = GetFixedDisksRootPaths().Except(importantRootFolders).Distinct().ToList();

            var diskSpace = GetDiskSpace(importantRootFolders)
                .Concat(GetDiskSpace(optionalRootFolders, true))
                .OrderBy(d => d.Path, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return diskSpace;
        }

        private IEnumerable<string> GetConfiguredRootPaths()
        {
            var seriesRoots = _rootFolderService.All()
                .Select(root => root.Path);

            var movieRoots = _movieRootFolderService.All()
                .Select(root => root.Path);

            return seriesRoots
                .Concat(movieRoots)
                .Where(path => path.IsNotNullOrWhiteSpace())
                .Where(path => path.IsPathValid(PathValidationType.CurrentOs))
                .Where(path => _diskProvider.FolderExists(path))
                .Distinct();
        }

        private IEnumerable<string> GetFixedDisksRootPaths()
        {
            return _diskProvider.GetMounts()
                .Where(d => d.DriveType is DriveType.Fixed or DriveType.Network)
                .Where(d => !_regexSpecialDrive.IsMatch(d.RootDirectory))
                .Select(d => d.RootDirectory);
        }

        private IEnumerable<DiskSpace> GetDiskSpace(IEnumerable<string> paths, bool suppressWarnings = false)
        {
            foreach (var path in paths)
            {
                DiskSpace diskSpace = null;

                try
                {
                    var freeSpace = _diskProvider.GetAvailableSpace(path);
                    var totalSpace = _diskProvider.GetTotalSize(path);

                    if (!freeSpace.HasValue || !totalSpace.HasValue)
                    {
                        continue;
                    }

                    diskSpace = new DiskSpace
                    {
                        Path = path,
                        FreeSpace = freeSpace.Value,
                        TotalSpace = totalSpace.Value
                    };

                    diskSpace.Label = _diskProvider.GetVolumeLabel(path);
                }
                catch (Exception ex)
                {
                    if (!suppressWarnings)
                    {
                        _logger.Warn(ex, "Unable to get free space for: " + path);
                    }
                }

                if (diskSpace != null)
                {
                    yield return diskSpace;
                }
            }
        }
    }
}
