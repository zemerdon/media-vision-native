using MediaVision.Core.Datastore.Events;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Qualities;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using MediaVision.SignalR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V5.Qualities;

[V5ApiController]
public class QualityDefinitionController :
    RestControllerWithSignalR<QualityDefinitionResource, QualityDefinition>,
    IHandle<CommandExecutedEvent>
{
    private readonly IQualityDefinitionService _qualityDefinitionService;
    private readonly IQualityProfileService _qualityProfileService;

    public QualityDefinitionController(
        IQualityDefinitionService qualityDefinitionService,
        IQualityProfileService qualityProfileService,
        IBroadcastSignalRMessage signalRBroadcaster)
        : base(signalRBroadcaster)
    {
        _qualityDefinitionService = qualityDefinitionService;
        _qualityProfileService = qualityProfileService;
    }

    [RestPutById]
    [Consumes("application/json")]
    [Produces("application/json")]
    public Results<Accepted<QualityDefinitionResource>, NotFound> Update([FromBody] QualityDefinitionResource resource)
    {
        var model = resource.ToModel();
        _qualityDefinitionService.Update(model);

        // An explicit unlimited (all-null) definition must also clear
        // previously saved limits on every Series quality profile.
        _qualityProfileService.UpdateAllSizeLimits(new QualityProfileSizeLimit(model));

        return TypedAccepted(model.Id);
    }

    protected override QualityDefinitionResource GetResourceById(int id)
    {
        return _qualityDefinitionService.GetById(id).ToResource();
    }

    [HttpGet]
    [Produces("application/json")]
    public Ok<List<QualityDefinitionResource>> GetAll()
    {
        return TypedResults.Ok(_qualityDefinitionService.All().ToResource());
    }

    [HttpPut]
    [Consumes("application/json")]
    [Produces("application/json")]
    public Ok<List<QualityDefinitionResource>> UpdateMany([FromBody] List<QualityDefinitionResource> resource)
    {
        // Read from request
        var qualityDefinitions = resource.ToModel().ToList();

        _qualityDefinitionService.UpdateMany(qualityDefinitions);

        var toUpdate = qualityDefinitions
            .Select(q => new QualityProfileSizeLimit(q))
            .ToArray();

        if (toUpdate.Any())
        {
            _qualityProfileService.UpdateAllSizeLimits(toUpdate);
        }

        return TypedResults.Ok(_qualityDefinitionService.All().ToResource());
    }

    [NonAction]
    public void Handle(CommandExecutedEvent message)
    {
        if (message.Command.Name == "ResetQualityDefinitions")
        {
            BroadcastResourceChange(ModelAction.Sync);
        }
    }
}
