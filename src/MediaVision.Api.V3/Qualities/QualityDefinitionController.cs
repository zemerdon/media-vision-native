using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore.Events;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Qualities;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using MediaVision.SignalR;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Qualities
{
    [V3ApiController]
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

            SharedValidator.RuleFor(c => c)
                .SetValidator(new QualityDefinitionResourceValidator());
        }

        [RestPutById]
        public ActionResult<QualityDefinitionResource> Update([FromBody] QualityDefinitionResource resource)
        {
            var model = resource.ToModel();
            _qualityDefinitionService.Update(model);

            // An explicit unlimited (all-null) definition must also clear
            // previously saved limits on every Series quality profile.
            _qualityProfileService.UpdateAllSizeLimits(new QualityProfileSizeLimit(model));

            return Accepted(model.Id);
        }

        protected override QualityDefinitionResource GetResourceById(int id)
        {
            return _qualityDefinitionService.GetById(id).ToResource();
        }

        [HttpGet]
        public List<QualityDefinitionResource> GetAll()
        {
            return _qualityDefinitionService.All().ToResource();
        }

        [HttpPut("update")]
        public object UpdateMany([FromBody] List<QualityDefinitionResource> resource)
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

            return Accepted(_qualityDefinitionService.All()
                .ToResource());
        }

        [HttpGet("limits")]
        public ActionResult<QualityDefinitionLimitsResource> GetLimits()
        {
            return Ok(new QualityDefinitionLimitsResource(
                QualityDefinitionLimits.Min,
                QualityDefinitionLimits.Max));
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
}
