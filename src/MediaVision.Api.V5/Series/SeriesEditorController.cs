using FluentValidation;
using MediaVision.Common.Extensions;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Tv;
using MediaVision.Core.Tv.Commands;
using MediaVision.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V5.Series;

[V5ApiController("series/editor")]
public class SeriesEditorController : Controller
{
    private readonly ISeriesService _seriesService;
    private readonly IManageCommandQueue _commandQueueManager;
    private readonly SeriesEditorValidator _seriesEditorValidator;

    public SeriesEditorController(ISeriesService seriesService, IManageCommandQueue commandQueueManager, SeriesEditorValidator seriesEditorValidator)
    {
        _seriesService = seriesService;
        _commandQueueManager = commandQueueManager;
        _seriesEditorValidator = seriesEditorValidator;
    }

    [HttpPut]
    [Consumes("application/json")]
    [Produces("application/json")]
    public Results<Ok<List<SeriesResource>>, BadRequest> SaveAll([FromBody] SeriesEditorResource resource)
    {
        var seriesToUpdate = _seriesService.GetSeries(resource.SeriesIds);
        var seriesToMove = new List<BulkMoveSeries>();

        foreach (var series in seriesToUpdate)
        {
            if (resource.Monitored.HasValue)
            {
                series.Monitored = resource.Monitored.Value;
            }

            if (resource.MonitorNewItems.HasValue)
            {
                series.MonitorNewItems = resource.MonitorNewItems.Value;
            }

            if (resource.QualityProfileId.HasValue)
            {
                series.QualityProfileId = resource.QualityProfileId.Value;
            }

            if (resource.SeriesType.HasValue)
            {
                series.SeriesType = resource.SeriesType.Value;
            }

            if (resource.SeasonFolder.HasValue)
            {
                series.SeasonFolder = resource.SeasonFolder.Value;
            }

            if (resource.RootFolderPath.IsNotNullOrWhiteSpace())
            {
                series.RootFolderPath = resource.RootFolderPath;
                seriesToMove.Add(new BulkMoveSeries
                {
                    SeriesId = series.Id,
                    SourcePath = series.Path
                });
            }

            if (resource.Tags != null)
            {
                var newTags = resource.Tags;
                var applyTags = resource.ApplyTags;

                switch (applyTags)
                {
                    case ApplyTags.Add:
                        newTags.ForEach(t => series.Tags.Add(t));
                        break;
                    case ApplyTags.Remove:
                        newTags.ForEach(t => series.Tags.Remove(t));
                        break;
                    case ApplyTags.Replace:
                        series.Tags = new HashSet<int>(newTags);
                        break;
                }
            }

            var validationResult = _seriesEditorValidator.Validate(series);

            if (!validationResult.IsValid)
            {
                throw new ValidationException(validationResult.Errors);
            }
        }

        if (resource.MoveFiles && seriesToMove.Any())
        {
            _commandQueueManager.Push(new BulkMoveSeriesCommand
            {
                DestinationRootFolder = resource.RootFolderPath,
                Series = seriesToMove
            });
        }

        return TypedResults.Ok(_seriesService.UpdateSeries(seriesToUpdate, !resource.MoveFiles).ToResource());
    }

    [HttpDelete]
    [Consumes("application/json")]
    public NoContent DeleteSeries([FromBody] SeriesEditorResource resource)
    {
        _seriesService.DeleteSeries(resource.SeriesIds, resource.DeleteFiles, resource.AddImportListExclusion);

        return TypedResults.NoContent();
    }
}
