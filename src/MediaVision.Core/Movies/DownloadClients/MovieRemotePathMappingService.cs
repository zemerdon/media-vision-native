using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaVision.Common.Cache;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using NLog;

namespace MediaVision.Core.Movies.DownloadClients
{
    public interface IMovieRemotePathMappingService
    {
        List<MovieRemotePathMapping> All();
        MovieRemotePathMapping Add(MovieRemotePathMapping mapping);
        void Remove(int id);
        MovieRemotePathMapping Get(int id);
        MovieRemotePathMapping Update(MovieRemotePathMapping mapping);
        OsPath RemapRemoteToLocal(string host, OsPath remotePath);
        OsPath RemapLocalToRemote(string host, OsPath localPath);
    }

    public class MovieRemotePathMappingService : IMovieRemotePathMappingService
    {
        private readonly IMovieRemotePathMappingRepository _repository;
        private readonly IDiskProvider _diskProvider;
        private readonly Logger _logger;
        private readonly ICached<List<MovieRemotePathMapping>> _cache;

        public MovieRemotePathMappingService(
            IMovieRemotePathMappingRepository repository,
            IDiskProvider diskProvider,
            ICacheManager cacheManager,
            Logger logger)
        {
            _repository = repository;
            _diskProvider = diskProvider;
            _logger = logger;
            _cache = cacheManager.GetCache<List<MovieRemotePathMapping>>(GetType());
        }

        public List<MovieRemotePathMapping> All()
        {
            return _cache.Get(
                "all",
                () => _repository.All().ToList(),
                TimeSpan.FromSeconds(10));
        }

        public MovieRemotePathMapping Add(MovieRemotePathMapping mapping)
        {
            NormalizeAndValidate(All(), mapping);
            var result = _repository.Insert(mapping);
            _cache.Clear();
            return result;
        }

        public void Remove(int id)
        {
            _repository.Delete(id);
            _cache.Clear();
        }

        public MovieRemotePathMapping Get(int id)
        {
            return _repository.Get(id);
        }

        public MovieRemotePathMapping Update(MovieRemotePathMapping mapping)
        {
            NormalizeAndValidate(All().Where(existing => existing.Id != mapping.Id).ToList(), mapping);
            var result = _repository.Update(mapping);
            _cache.Clear();
            return result;
        }

        public OsPath RemapRemoteToLocal(string host, OsPath remotePath)
        {
            if (remotePath.IsEmpty)
            {
                return remotePath;
            }

            foreach (var mapping in All())
            {
                if (host.Equals(mapping.Host, StringComparison.InvariantCultureIgnoreCase) &&
                    new OsPath(mapping.RemotePath).Contains(remotePath))
                {
                    var localPath =
                        new OsPath(mapping.LocalPath) +
                        (remotePath - new OsPath(mapping.RemotePath));

                    _logger.Debug(
                        "Remapped Movie remote path [{0}] to local path [{1}] for host [{2}]",
                        remotePath,
                        localPath,
                        host);

                    return localPath;
                }
            }

            return remotePath;
        }

        public OsPath RemapLocalToRemote(string host, OsPath localPath)
        {
            if (localPath.IsEmpty)
            {
                return localPath;
            }

            foreach (var mapping in All())
            {
                if (host.Equals(mapping.Host, StringComparison.InvariantCultureIgnoreCase) &&
                    new OsPath(mapping.LocalPath).Contains(localPath))
                {
                    var remotePath =
                        new OsPath(mapping.RemotePath) +
                        (localPath - new OsPath(mapping.LocalPath));

                    _logger.Debug(
                        "Remapped Movie local path [{0}] to remote path [{1}] for host [{2}]",
                        localPath,
                        remotePath,
                        host);

                    return remotePath;
                }
            }

            return localPath;
        }

        private void NormalizeAndValidate(
            List<MovieRemotePathMapping> existing,
            MovieRemotePathMapping mapping)
        {
            mapping.LocalPath = new OsPath(mapping.LocalPath).AsDirectory().FullPath;
            mapping.RemotePath = new OsPath(mapping.RemotePath).AsDirectory().FullPath;

            if (mapping.Host.IsNullOrWhiteSpace())
            {
                throw new ArgumentException("Invalid Host");
            }

            if (mapping.RemotePath.StartsWith(" "))
            {
                throw new ArgumentException("Remote Path must not start with a space");
            }

            var remotePath = new OsPath(mapping.RemotePath);
            var localPath = new OsPath(mapping.LocalPath);

            if (remotePath.IsEmpty)
            {
                throw new ArgumentException("Invalid RemotePath. RemotePath cannot be empty.");
            }

            if (localPath.IsEmpty || !localPath.IsRooted)
            {
                throw new ArgumentException(
                    "Invalid LocalPath. LocalPath cannot be empty and must not be the root.");
            }

            if (!_diskProvider.FolderExists(localPath.FullPath))
            {
                throw new DirectoryNotFoundException(
                    "Can't add mount point directory that doesn't exist.");
            }

            if (existing.Exists(
                    item => item.Host == mapping.Host &&
                            item.RemotePath == mapping.RemotePath))
            {
                throw new InvalidOperationException("RemotePath already configured.");
            }
        }
    }
}
