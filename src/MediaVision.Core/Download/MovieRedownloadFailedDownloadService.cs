using MediaVision.Core.IndexerSearch;
using MediaVision.Core.Messaging;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.DownloadClients;
using MediaVision.Core.Parser.Model;
using NLog;

namespace MediaVision.Core.Download
{
    public class MovieRedownloadFailedDownloadService : IHandle<MovieDownloadFailedEvent>
    {
        private readonly IMovieDownloadConfigService _configService;
        private readonly IManageCommandQueue _commandQueueManager;
        private readonly Logger _logger;

        public MovieRedownloadFailedDownloadService(
            IMovieDownloadConfigService configService,
            IManageCommandQueue commandQueueManager,
            Logger logger)
        {
            _configService = configService;
            _commandQueueManager = commandQueueManager;
            _logger = logger;
        }

        [EventHandleOrder(EventHandleOrder.Last)]
        public void Handle(MovieDownloadFailedEvent message)
        {
            if (message.SkipRedownload)
            {
                _logger.Debug("Skip redownloading failed Movie requested by user");
                return;
            }

            if (message.MovieId <= 0)
            {
                _logger.Warn("Unable to redownload failed Movie because no local Movie ID was supplied");
                return;
            }

            var config = _configService.GetConfig();

            if (!config.AutoRedownloadFailed)
            {
                _logger.Debug("Auto redownloading failed Movies is disabled");
                return;
            }

            if (message.ReleaseSource == ReleaseSourceType.InteractiveSearch &&
                !config.AutoRedownloadFailedFromInteractiveSearch)
            {
                _logger.Debug(
                    "Auto redownloading failed Movies from interactive search is disabled");
                return;
            }

            _logger.Debug(
                "Failed Movie download for Movie ID {0}; queueing automatic Movie search",
                message.MovieId);

            _commandQueueManager.Push(new MovieSearchCommand(message.MovieId));
        }
    }
}
