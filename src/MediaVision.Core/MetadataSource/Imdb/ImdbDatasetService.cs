using System;
using System.IO;
using MediaVision.Common.Disk;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Http;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.MetadataSource.Imdb.Commands;
using NLog;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public interface IImdbDatasetService
    {
        bool ShouldRefreshOnSchedule();
        void BuildIndex();
    }

    public class ImdbDatasetService : IImdbDatasetService, IExecute<RefreshImdbDatasetCommand>
    {
        private const string BasicsUrl = "https://datasets.imdbws.com/title.basics.tsv.gz";
        private const string EpisodesUrl = "https://datasets.imdbws.com/title.episode.tsv.gz";
        private static readonly TimeSpan MaxAge = TimeSpan.FromDays(7);

        private readonly IHttpClient _httpClient;
        private readonly IImdbIndex _index;
        private readonly IAppFolderInfo _appFolderInfo;
        private readonly IDiskProvider _diskProvider;
        private readonly Logger _logger;

        public ImdbDatasetService(IHttpClient httpClient,
                                  IImdbIndex index,
                                  IAppFolderInfo appFolderInfo,
                                  IDiskProvider diskProvider,
                                  Logger logger)
        {
            _httpClient = httpClient;
            _index = index;
            _appFolderInfo = appFolderInfo;
            _diskProvider = diskProvider;
            _logger = logger;
        }

        public bool ShouldRefreshOnSchedule()
        {
            if (!_index.Exists())
            {
                return false;
            }

            var builtAt = _index.LastBuilt();
            return builtAt == null || DateTime.UtcNow - builtAt.Value > MaxAge;
        }

        public void BuildIndex()
        {
            var token = Guid.NewGuid().ToString("N");
            var basicsPath = Path.Combine(_appFolderInfo.TempFolder, $"media-vision-imdb-basics-{token}.tsv.gz");
            var episodesPath = Path.Combine(_appFolderInfo.TempFolder, $"media-vision-imdb-episodes-{token}.tsv.gz");

            try
            {
                _logger.ProgressInfo("Downloading IMDb title dataset");
                _httpClient.DownloadFile(BasicsUrl, basicsPath);

                _logger.ProgressInfo("Downloading IMDb episode dataset");
                _httpClient.DownloadFile(EpisodesUrl, episodesPath);

                _logger.ProgressInfo("Building Media Vision IMDb index");

                var builtAt = DateTime.UtcNow;

                _index.Rebuild(writer =>
                {
                    ImportTitles(basicsPath, writer);
                    ImportEpisodes(episodesPath, writer);
                },
                    builtAt);
            }
            finally
            {
                DeleteTemporaryFile(basicsPath);
                DeleteTemporaryFile(episodesPath);
            }
        }

        public void Execute(RefreshImdbDatasetCommand message)
        {
            if (message.Trigger == CommandTrigger.Manual || ShouldRefreshOnSchedule())
            {
                BuildIndex();
            }
            else
            {
                _logger.Debug("Skipping IMDb dataset refresh because no existing index is due for refresh");
            }
        }

        private void ImportTitles(string path, IImdbIndexWriter writer)
        {
            var count = 0;

            using (var stream = _diskProvider.OpenReadStream(path))
            {
                foreach (var title in ImdbTsvReader.ReadTitles(stream))
                {
                    writer.AddTitle(title);
                    count++;
                }
            }

            _logger.Debug("Read {0} IMDb TV title rows", count);
        }

        private void ImportEpisodes(string path, IImdbIndexWriter writer)
        {
            var count = 0;

            using (var stream = _diskProvider.OpenReadStream(path))
            {
                foreach (var episode in ImdbTsvReader.ReadEpisodes(stream))
                {
                    writer.AddEpisode(episode);
                    count++;
                }
            }

            _logger.Debug("Read {0} IMDb episode relationship rows", count);
        }

        private void DeleteTemporaryFile(string path)
        {
            try
            {
                if (_diskProvider.FileExists(path))
                {
                    _diskProvider.DeleteFile(path);
                }
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Unable to delete temporary IMDb dataset file {0}", path);
            }
        }
    }
}
