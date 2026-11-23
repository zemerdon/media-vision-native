using System;
using System.Linq;
using System.Threading.Tasks;
using MediaVision.Common.EnsureThat;
using MediaVision.Common.Extensions;
using MediaVision.Common.Http;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Common.TPL;
using MediaVision.Core.Download.Clients;
using MediaVision.Core.Download.Pending;
using MediaVision.Core.Exceptions;
using MediaVision.Core.Indexers;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.DownloadClients;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Parser.Model;
using NLog;

namespace MediaVision.Core.Download
{
    public interface IMovieDownloadService
    {
        Task DownloadReport(RemoteMovie remoteMovie, int? downloadClientId);
        Task DownloadInteractiveOverride(RemoteMovie remoteMovie, int? downloadClientId);
    }

    public class MovieDownloadService : IMovieDownloadService
    {
        private readonly IMovieProvideDownloadClient _downloadClientProvider;
        private readonly IMovieDownloadClientStatusService _downloadClientStatusService;
        private readonly IMovieIndexerFactory _indexerFactory;
        private readonly IMovieIndexerStatusService _indexerStatusService;
        private readonly IMovieSeedConfigProvider _seedConfigProvider;
        private readonly IRateLimitService _rateLimitService;
        private readonly IEventAggregator _eventAggregator;
        private readonly IMovieReleaseDecisionService _movieReleaseDecisionService;
        private readonly Logger _logger;

        public MovieDownloadService(
            IMovieProvideDownloadClient downloadClientProvider,
            IMovieDownloadClientStatusService downloadClientStatusService,
            IMovieIndexerFactory indexerFactory,
            IMovieIndexerStatusService indexerStatusService,
            IMovieSeedConfigProvider seedConfigProvider,
            IRateLimitService rateLimitService,
            IEventAggregator eventAggregator,
            IMovieReleaseDecisionService movieReleaseDecisionService,
            Logger logger)
        {
            _downloadClientProvider = downloadClientProvider;
            _downloadClientStatusService = downloadClientStatusService;
            _indexerFactory = indexerFactory;
            _indexerStatusService = indexerStatusService;
            _seedConfigProvider = seedConfigProvider;
            _rateLimitService = rateLimitService;
            _eventAggregator = eventAggregator;
            _movieReleaseDecisionService = movieReleaseDecisionService;
            _logger = logger;
        }

        public Task DownloadReport(RemoteMovie remoteMovie, int? downloadClientId)
        {
            return DownloadReportCore(remoteMovie, downloadClientId, false);
        }

        public Task DownloadInteractiveOverride(RemoteMovie remoteMovie, int? downloadClientId)
        {
            return DownloadReportCore(remoteMovie, downloadClientId, true);
        }

        private async Task DownloadReportCore(
            RemoteMovie remoteMovie,
            int? downloadClientId,
            bool interactiveOverride)
        {
            Ensure.That(remoteMovie.Movie, () => remoteMovie.Movie).IsNotNull();
            Ensure.That(remoteMovie.Release, () => remoteMovie.Release).IsNotNull();

            // Re-evaluate against CURRENT settings even for cached interactive
            // searches. A one-click override can waive preference rejections,
            // never identity, explicit blocklisting or the Optimize contract.
            _movieReleaseDecisionService.Evaluate(remoteMovie);
            if (interactiveOverride)
            {
                var unsafeReason = MovieManualGrabOverridePolicy.GetUnsafeReason(remoteMovie);
                if (unsafeReason != null)
                {
                    throw new ReleaseDownloadException(remoteMovie.Release, unsafeReason);
                }

                if (!remoteMovie.DownloadAllowed)
                {
                    _logger.Info(
                        "User requested Movie interactive preference override for {0} ({1}) from indexer {2}; reasons: {3}",
                        remoteMovie.Movie.Title,
                        remoteMovie.Movie.Year,
                        remoteMovie.Release.Indexer,
                        string.Join("; ", remoteMovie.Rejections.Select(rejection => rejection.Message)));
                }
            }
            else if (!remoteMovie.DownloadAllowed)
            {
                throw new ReleaseDownloadException(
                    remoteMovie.Release,
                    string.Join("; ", remoteMovie.Rejections.Select(rejection => rejection.Message)));
            }

            var filterBlockedClients = remoteMovie.Release.PendingReleaseReason == PendingReleaseReason.DownloadClientUnavailable;

            if (downloadClientId.HasValue)
            {
                var client = _downloadClientProvider.Get(downloadClientId.Value);
                if (client == null || client.Protocol != remoteMovie.Release.DownloadProtocol)
                {
                    throw new DownloadClientUnavailableException(
                        $"Selected Movie download client '{downloadClientId.Value}' does not support {remoteMovie.Release.DownloadProtocol}");
                }

                await DownloadReport(remoteMovie, client);
                return;
            }

            var clients = _downloadClientProvider
                .GetDownloadClients(
                    remoteMovie.Release.DownloadProtocol,
                    remoteMovie.Release.IndexerId,
                    filterBlockedClients,
                    remoteMovie.Movie.Tags)
                .ToList();

            if (clients.Empty())
            {
                throw new DownloadClientUnavailableException(
                    $"No Movie {remoteMovie.Release.DownloadProtocol} download client available");
            }

            foreach (var client in clients)
            {
                try
                {
                    await DownloadReport(remoteMovie, client);
                    _downloadClientProvider.ReportSuccessfulDownloadClient(
                        remoteMovie.Release.DownloadProtocol,
                        client.Definition.Id);
                    return;
                }
                catch (DownloadClientException ex)
                {
                    _logger.Trace(ex, "Unable to add Movie report to download client: {0}", client.Definition.Name);
                }
            }

            throw new DownloadClientUnavailableException(
                "All Movie '{0}' download clients failed",
                remoteMovie.Release.DownloadProtocol);
        }

        private async Task DownloadReport(RemoteMovie remoteMovie, IMovieDownloadClient client)
        {
            if (remoteMovie.Release.DownloadUrl.IsNotNullOrWhiteSpace() &&
                !remoteMovie.Release.DownloadUrl.StartsWith("magnet:"))
            {
                var url = new HttpUri(remoteMovie.Release.DownloadUrl);
                await _rateLimitService.WaitAndPulseAsync(url.Host, TimeSpan.FromSeconds(2));
            }

            remoteMovie.SeedConfiguration = _seedConfigProvider.GetSeedConfiguration(remoteMovie.Release.IndexerId);

            IMovieIndexer indexer = null;
            if (remoteMovie.Release.IndexerId > 0)
            {
                indexer = _indexerFactory.GetInstance(_indexerFactory.Get(remoteMovie.Release.IndexerId));
            }

            string clientDownloadId;

            try
            {
                clientDownloadId = await client.Download(remoteMovie, indexer);
                _downloadClientStatusService.RecordSuccess(client.Definition.Id);
                _indexerStatusService.RecordSuccess(remoteMovie.Release.IndexerId);
            }
            catch (ReleaseDownloadException ex)
            {
                if (ex.InnerException is TooManyRequestsException http429)
                {
                    _indexerStatusService.RecordFailure(remoteMovie.Release.IndexerId, http429.RetryAfter);
                }
                else
                {
                    _indexerStatusService.RecordFailure(remoteMovie.Release.IndexerId);
                }

                throw;
            }

            var grabbedEvent = new MovieGrabbedEvent(remoteMovie)
            {
                DownloadClient = client.Name,
                DownloadClientId = client.Definition.Id,
                DownloadClientName = client.Definition.Name,
                DownloadId = clientDownloadId
            };

            _logger.ProgressInfo(
                "Movie report for {0} ({1}) sent to {2}. Indexer {3}. {4}",
                remoteMovie.Movie.Title,
                remoteMovie.Movie.Year,
                client.Definition.Name,
                remoteMovie.Release.Indexer,
                remoteMovie.Release.Title);

            _eventAggregator.PublishEvent(grabbedEvent);
        }
    }
}
