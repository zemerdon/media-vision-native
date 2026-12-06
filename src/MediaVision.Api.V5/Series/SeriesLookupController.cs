using MediaVision.Common.Http;
using MediaVision.Core.Exceptions;
using MediaVision.Core.ImportLists.Exclusions;
using MediaVision.Core.MediaCover;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.SkyHook;
using MediaVision.Core.Organizer;
using MediaVision.Core.SeriesStats;
using MediaVision.Core.Tv;
using MediaVision.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V5.Series;

[V5ApiController("series/lookup")]
public class SeriesLookupController : Controller
{
    private readonly ISearchForNewSeries _searchProxy;
    private readonly IBuildFileNames _fileNameBuilder;
    private readonly IMapCoversToLocal _coverMapper;
    private readonly IImportListExclusionService _importListExclusionService;
    private readonly ITvdbSeriesSearch _tvdbSearch;
    private readonly IProvideSeriesInfo _tvdbSeriesInfo;
    private readonly ISeriesMetadataPreferencesService _seriesPreferences;

    public SeriesLookupController(ISearchForNewSeries searchProxy, IBuildFileNames fileNameBuilder, IMapCoversToLocal coverMapper, IImportListExclusionService importListExclusionService, ITvdbSeriesSearch tvdbSearch, IProvideSeriesInfo tvdbSeriesInfo, ISeriesMetadataPreferencesService seriesPreferences)
    {
        _searchProxy = searchProxy;
        _fileNameBuilder = fileNameBuilder;
        _coverMapper = coverMapper;
        _importListExclusionService = importListExclusionService;
        _tvdbSearch = tvdbSearch;
        _tvdbSeriesInfo = tvdbSeriesInfo;
        _seriesPreferences = seriesPreferences;
    }

    [HttpGet]
    public Ok<IEnumerable<SeriesResource>> Search(
        [FromQuery] string term,
        [FromQuery] bool importMode = false,
        [FromQuery] string? seasonNumbers = null,
        [FromQuery] bool independentVerification = false)
    {
        // Folder season numbers are optional, untrusted, and strictly bounded.
        // No paths or media data are accepted by this endpoint.
        var observed = (seasonNumbers ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Take(128)
            .Select(number => int.TryParse(number, out var parsed) &&
                              parsed is >= 1 and <= 99 ? parsed : 0)
            .Where(number => number > 0)
            .Distinct()
            .Take(99)
            .ToArray();

        // Delegate to the same manager-scoped distinct-provider policy as
        // the V3 API. A TVDb-primary import must actually query IMDb;
        // never use a second TVDb lookup as independent confirmation.
        if (independentVerification)
        {
            return TypedResults.Ok(importMode
                ? MapToResource(_searchProxy.SearchForNewSeriesIndependent(term), importMode)
                : Enumerable.Empty<SeriesResource>());
        }

        var results = importMode
            ? _searchProxy.SearchForNewSeriesImport(term, observed)
            : _searchProxy.SearchForNewSeries(term);
        return TypedResults.Ok(MapToResource(results, importMode, observed));
    }

    [HttpGet("importIdentity")]
    public Ok<IEnumerable<SeriesResource>> VerifyImportIdentity(
        [FromQuery] string term,
        [FromQuery] string[] labels,
        [FromQuery] string? seasonNumbers = null,
        [FromQuery] int datedSeasonCount = 0)
    {
        var raw = (seasonNumbers ?? string.Empty).Split(',');
        if (raw.Length > 99 || raw.Any(n => !int.TryParse(n, out var number) || number is < 1 or > 99))
        {
            return TypedResults.Ok(Enumerable.Empty<SeriesResource>());
        }

        var result = _searchProxy.VerifyImportDirectoryIdentity(term, labels, raw.Select(int.Parse).ToArray(), datedSeasonCount);
        return TypedResults.Ok(MapToResource(result, true).Select(resource =>
        {
            resource.LookupVerifiedImportFolder = term;
            return resource;
        }));
    }

    [HttpPost("importDecision")]
    public IActionResult DecideImportMatch([FromBody] SeriesImportMatchRequest request)
    {
        var decision = _searchProxy.DecideImportMatch(request);
        var candidates = MapToResource(decision.Candidates, true).ToList();
        SeriesResource? selected = null;
        if (decision.Status == "confirmed" && decision.Selected != null && candidates.Count == 1)
        {
            selected = candidates[0];
            selected.LookupVerifiedImportFolder = request.Folder;
            selected.LookupLinkedTvdbId = decision.LinkedTvdbId;
        }

        return Ok(new
        {
            Status = selected != null ? "confirmed" : decision.Status == "confirmed" ? "review" : decision.Status,
            Reason = decision.Reason,
            ReviewEvidence = decision.ReviewEvidence,
            Candidates = candidates,
            Selected = selected,
            Suggested = decision.Status == "review" && decision.Suggested != null
                ? MapToResource(new[] { decision.Suggested }, true).Single() : null
        });
    }

    private int? TryCorroborateSeasonCount(MediaVision.Core.Tv.Series imdb)
    {
        try
        {
            // A search by exact IMDb ID, never by a guessed title. Refuse
            // multiple TVDB identities rather than taking the first result.
            var matching = (_tvdbSearch.SearchForNewSeriesByImdbId(imdb.ImdbId)
                ?? new List<MediaVision.Core.Tv.Series>())
                .Where(item =>
                    item.TvdbId > 0 &&
                    string.Equals(item.ImdbId, imdb.ImdbId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (matching.Count != 1)
            {
                return null;
            }

            var detailed = _tvdbSeriesInfo.GetSeriesInfo(matching[0].TvdbId);
            if (detailed == null)
            {
                return null;
            }

            return SeriesImportSeasonCapacity.CorroboratedSeasonCount(
                imdb, detailed.Item1, detailed.Item2);
        }
        catch (SkyHookException)
        {
            return null;
        }
        catch (SeriesNotFoundException)
        {
            return null;
        }
        catch (HttpException)
        {
            return null;
        }
    }

    private IEnumerable<SeriesResource> MapToResource(
        IEnumerable<MediaVision.Core.Tv.Series> series,
        bool importMode,
        IReadOnlyCollection<int>? observed = null)
    {
        var candidates = series.ToList();

        // Only when IMDb is configured as the Series primary and TVDB is
        // already enabled as the independent Series source. Never borrow
        // another manager's provider state. Verification is optional and
        // strictly bounded to at most eight continuing/ended IDs.
        var prefs = importMode && observed?.Any(n => n > 1) == true
            ? _seriesPreferences.Get()
            : null;
        var eligible = candidates.Where(c =>
            c.MetadataSource == SeriesMetadataSource.Imdb &&
            (c.Status == SeriesStatusType.Ended ||
             c.Status == SeriesStatusType.Continuing) &&
            !string.IsNullOrWhiteSpace(c.ImdbId) &&
            c.Seasons?.Count > 0).ToList();
        var verifySeasonCapacities =
            prefs?.PrimarySource == SeriesMetadataSource.Imdb &&
            prefs.TvdbEnabled && eligible.Count is >= 1 and <= 8;

        foreach (var currentSeries in candidates)
        {
            var resource = currentSeries.ToResource();
            if (verifySeasonCapacities && eligible.Contains(currentSeries))
            {
                resource.LookupCorroboratedSeasonCount =
                    TryCorroborateSeasonCount(currentSeries);
            }

            if (importMode && currentSeries.MetadataSource == SeriesMetadataSource.Imdb)
            {
                resource.PreviewActors = currentSeries.Actors?
                    .Where(actor => !string.IsNullOrWhiteSpace(actor.Name))
                    .Take(3)
                    .Select(actor => actor.Name)
                    .ToList();
            }

            _coverMapper.ConvertToLocalUrls(resource.Id, resource.Images, resource.Added);

            var poster = currentSeries.Images.FirstOrDefault(c => c.CoverType == MediaCoverTypes.Poster);

            if (poster != null)
            {
                resource.RemotePoster = poster.RemoteUrl;
            }

            resource.Folder = _fileNameBuilder.GetSeriesFolder(currentSeries);
            resource.Statistics = new SeriesStatistics().ToResource(resource.Seasons);
            resource.IsExcluded = _importListExclusionService.FindByTvdbId(currentSeries.TvdbId) is not null;

            yield return resource;
        }
    }
}
