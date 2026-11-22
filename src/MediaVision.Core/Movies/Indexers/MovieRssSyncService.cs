using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.DecisionEngine;
using MediaVision.Core.Download;
using MediaVision.Core.Download.Clients;
using MediaVision.Core.Download.Pending;
using MediaVision.Core.Exceptions;
using MediaVision.Core.Indexers;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Movies.Download.Pending;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Parser;
using MediaVision.Core.Parser.Model;
using NLog;

namespace MediaVision.Core.Movies.Indexers;

public class MovieRssSyncService : IExecute<MovieRssSyncCommand>
{
    private readonly IMovieIndexerFactory _indexerFactory;
    private readonly IMovieParsingService _parsingService;
    private readonly IMovieReleaseDecisionService _decisionService;
    private readonly IMovieReleasePrioritizationService _prioritizationService;
    private readonly IMovieDownloadService _downloadService;
    private readonly IMoviePendingReleaseService _pendingReleaseService;
    private readonly Logger _logger;

    public MovieRssSyncService(
        IMovieIndexerFactory indexerFactory,
        IMovieParsingService parsingService,
        IMovieReleaseDecisionService decisionService,
        IMovieReleasePrioritizationService prioritizationService,
        IMovieDownloadService downloadService,
        IMoviePendingReleaseService pendingReleaseService,
        Logger logger)
    {
        _indexerFactory = indexerFactory;
        _parsingService = parsingService;
        _decisionService = decisionService;
        _prioritizationService = prioritizationService;
        _downloadService = downloadService;
        _pendingReleaseService = pendingReleaseService;
        _logger = logger;
    }

    public void Execute(MovieRssSyncCommand message)
    {
        Sync().GetAwaiter().GetResult();
    }

    private async Task Sync()
    {
        var indexers = _indexerFactory.RssEnabled();

        if (indexers.Count == 0)
        {
            _logger.Warn("No available Movie RSS indexers. Check Movie indexer configuration.");
            return;
        }

        _logger.ProgressInfo("Starting Movie RSS Sync. {0} Movie indexers", indexers.Count);

        var enabledIndexers = indexers.ToDictionary(indexer => indexer.Definition.Id);
        var candidates = new List<RemoteMovie>();
        var pendingIds = new Dictionary<RemoteMovie, int>();
        var pendingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var pending in _pendingReleaseService.All())
        {
            if (!enabledIndexers.TryGetValue(pending.Release.IndexerId, out var indexer))
            {
                continue;
            }

            var remoteMovie = MapRelease(pending.Release, indexer);

            if (remoteMovie?.Movie == null)
            {
                // A missing local match may be temporary. Keep the saved release
                // for a later sync, but allow new RSS reports to be evaluated.
                _logger.Debug("Keeping unresolved Movie RSS pending release {0} for retry.", pending.Id);
                continue;
            }

            if (remoteMovie.Movie.Id != pending.MovieId ||
                !remoteMovie.Movie.Monitored ||
                !IndexerAppliesToMovie(indexer, remoteMovie.Movie))
            {
                _pendingReleaseService.Delete(pending.Id);
                continue;
            }

            pending.Release.PendingReleaseReason = pending.Reason;
            _decisionService.Evaluate(remoteMovie);

            if (remoteMovie.DownloadAllowed)
            {
                pendingKeys.Add(GetReleaseKey(pending.Release));
                candidates.Add(remoteMovie);
                pendingIds[remoteMovie] = pending.Id;
                continue;
            }

            if (HasTemporaryRejection(remoteMovie))
            {
                pendingKeys.Add(GetReleaseKey(pending.Release));
                _pendingReleaseService.AddOrUpdate(remoteMovie, PendingReleaseReason.Delay);
                continue;
            }

            _pendingReleaseService.Delete(pending.Id);
        }

        var batches = await Task.WhenAll(indexers.Select(FetchIndexer));

        foreach (var batch in batches)
        {
            foreach (var release in batch.Releases)
            {
                var releaseKey = GetReleaseKey(release);

                if (pendingKeys.Contains(releaseKey))
                {
                    continue;
                }

                var remoteMovie = MapRelease(release, batch.Indexer);

                if (remoteMovie == null ||
                    !remoteMovie.Movie.Monitored ||
                    !IndexerAppliesToMovie(batch.Indexer, remoteMovie.Movie))
                {
                    continue;
                }

                _decisionService.Evaluate(remoteMovie);

                if (remoteMovie.DownloadAllowed)
                {
                    candidates.Add(remoteMovie);
                    continue;
                }

                if (HasTemporaryRejection(remoteMovie))
                {
                    _pendingReleaseService.AddOrUpdate(
                        remoteMovie,
                        PendingReleaseReason.Delay);
                    pendingKeys.Add(releaseKey);
                }
            }
        }

        var deduped = candidates
            .GroupBy(candidate => GetReleaseKey(candidate.Release))
            .Select(group => group.First())
            .ToList();

        var grabbed = 0;

        foreach (var movieGroup in deduped.GroupBy(candidate => candidate.Movie.Id))
        {
            var prioritized = _prioritizationService.Prioritize(movieGroup);
            if (await TryGrab(prioritized, pendingIds))
            {
                grabbed++;
            }
        }

        _logger.ProgressInfo(
            "Movie RSS Sync Completed. Reports mapped: {0}, Movies grabbed: {1}, Pending: {2}",
            deduped.Count,
            grabbed,
            _pendingReleaseService.All().Count);
    }

    private RemoteMovie MapRelease(ReleaseInfo release, IMovieIndexer indexer)
    {
        var remoteMovie = _parsingService.ParseAndMap(release.Title, release.ImdbId);

        if (remoteMovie?.Movie == null)
        {
            return null;
        }

        remoteMovie.Release = release;
        remoteMovie.MovieRequested = false;
        remoteMovie.ReleaseSource = ReleaseSourceType.Rss;

        return remoteMovie;
    }

    private async Task<(IMovieIndexer Indexer, IList<ReleaseInfo> Releases)> FetchIndexer(
        IMovieIndexer indexer)
    {
        try
        {
            var releases = await indexer.FetchRecent();
            return (indexer, releases);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error during Movie RSS Sync for indexer {0}", indexer.Definition.Name);
            return (indexer, Array.Empty<ReleaseInfo>());
        }
    }

    private async Task<bool> TryGrab(
        IReadOnlyList<RemoteMovie> releases,
        IReadOnlyDictionary<RemoteMovie, int> pendingIds)
    {
        var unavailableProtocols = new HashSet<DownloadProtocol>();

        foreach (var release in releases)
        {
            var protocol = release.Release.DownloadProtocol;

            if (unavailableProtocols.Contains(protocol))
            {
                continue;
            }

            try
            {
                await _downloadService.DownloadReport(release, null);
                _pendingReleaseService.DeleteForMovie(release.Movie.Id);
                return true;
            }
            catch (ReleaseUnavailableException)
            {
                if (pendingIds.TryGetValue(release, out var pendingId))
                {
                    _pendingReleaseService.Delete(pendingId);
                }

                _logger.Warn(
                    "Movie RSS release '{0}' is no longer available; trying the next allowed release.",
                    release.Release.Title);
            }
            catch (DownloadClientUnavailableException ex)
            {
                unavailableProtocols.Add(protocol);
                _pendingReleaseService.AddOrUpdate(
                    release,
                    PendingReleaseReason.DownloadClientUnavailable);
                _logger.Debug(
                    ex,
                    "Movie RSS {0} download client unavailable; keeping the release in Movie pending state.",
                    protocol);
            }
            catch (DownloadClientAuthenticationException ex)
            {
                unavailableProtocols.Add(protocol);
                _pendingReleaseService.AddOrUpdate(
                    release,
                    PendingReleaseReason.DownloadClientUnavailable);
                _logger.Debug(
                    ex,
                    "Movie RSS {0} download client authentication failed; keeping the release in Movie pending state.",
                    protocol);
            }
            catch (Exception ex)
            {
                _pendingReleaseService.AddOrUpdate(
                    release,
                    PendingReleaseReason.DownloadClientUnavailable);
                _logger.Warn(
                    ex,
                    "Couldn't add Movie RSS release '{0}' to the download queue; keeping it in Movie pending state.",
                    release.Release.Title);
            }
        }

        return false;
    }

    private static bool HasTemporaryRejection(RemoteMovie remoteMovie)
    {
        return remoteMovie.Rejections.Any(rejection =>
            rejection.Type == RejectionType.Temporary);
    }

    private static bool IndexerAppliesToMovie(IMovieIndexer indexer, Movie movie)
    {
        return indexer.Definition.Tags.Count == 0 ||
               indexer.Definition.Tags.Intersect(movie.Tags).Any();
    }

    private static string GetReleaseKey(ReleaseInfo release)
    {
        if (!string.IsNullOrWhiteSpace(release.Guid))
        {
            return $"indexer:{release.IndexerId}:guid:{release.Guid}";
        }

        if (!string.IsNullOrWhiteSpace(release.DownloadUrl))
        {
            return $"indexer:{release.IndexerId}:url:{release.DownloadUrl}";
        }

        return $"fallback:{release.IndexerId}:{release.Title}";
    }
}
