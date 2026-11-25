using MediaVision.Core.Tv;
using MediaVision.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V5.SeasonPass;

[V5ApiController]
public class SeasonPassController : Controller
{
    private readonly ISeriesService _seriesService;
    private readonly IEpisodeMonitoredService _episodeMonitoredService;

    public SeasonPassController(ISeriesService seriesService, IEpisodeMonitoredService episodeMonitoredService)
    {
        _seriesService = seriesService;
        _episodeMonitoredService = episodeMonitoredService;
    }

    // Details-page operation: the route is the only source of the target ID.
    [HttpPost("{seriesId:int}")]
    [Consumes("application/json")]
    public IActionResult UpdateSingle([FromRoute] int seriesId, [FromBody] MonitoringOptionsResource? resource)
    {
        if (seriesId <= 0 || resource is null ||
            !global::System.Enum.IsDefined(resource.Monitor) ||
            resource.Monitor is MonitorTypes.Unknown or MonitorTypes.Skip)
        {
            return BadRequest();
        }

        var series = _seriesService.GetSeries(seriesId);
        var monitoredOverride = resource.Monitor.GetSeriesMonitoredOverride();

        if (monitoredOverride.HasValue)
        {
            series.Monitored = monitoredOverride.Value;
        }

        _episodeMonitoredService.SetEpisodeMonitoredStatus(series, resource.ToModel());

        return new NoContentResult();
    }

    [HttpPost]
    [Consumes("application/json")]
    public NoContent UpdateAll([FromBody] SeasonPassResource resource)
    {
        var seriesToUpdate = _seriesService.GetSeries(resource.Series.Select(s => s.Id));

        foreach (var s in resource.Series)
        {
            var series = seriesToUpdate.Single(c => c.Id == s.Id);

            if (s.Monitored.HasValue)
            {
                series.Monitored = s.Monitored.Value;
            }

            if (s.Seasons.Any())
            {
                foreach (var seriesSeason in series.Seasons)
                {
                    var season = s.Seasons.FirstOrDefault(c => c.SeasonNumber == seriesSeason.SeasonNumber);

                    if (season != null)
                    {
                        seriesSeason.Monitored = season.Monitored;
                    }
                }
            }

            if (resource.MonitoringOptions != null)
            {
                var monitoredOverride = resource.MonitoringOptions.Monitor.GetSeriesMonitoredOverride();

                if (monitoredOverride.HasValue)
                {
                    series.Monitored = monitoredOverride.Value;
                }
            }

            _episodeMonitoredService.SetEpisodeMonitoredStatus(series, resource.MonitoringOptions.ToModel());
        }

        return TypedResults.NoContent();
    }
}
