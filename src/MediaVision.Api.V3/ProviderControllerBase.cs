using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using FluentValidation.Results;
using MediaVision.Api.V3.Indexers;
using MediaVision.Common.Extensions;
using MediaVision.Common.Serializer;
using MediaVision.Core.Datastore.Events;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider;
using MediaVision.Core.ThingiProvider.Events;
using MediaVision.Core.Validation;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using MediaVision.SignalR;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3
{
    public abstract class ProviderControllerBase<TProviderResource, TBulkProviderResource, TProvider, TProviderDefinition> : RestControllerWithSignalR<TProviderResource, TProviderDefinition>,
        IHandle<ProviderAddedEvent<TProvider>>,
        IHandle<ProviderUpdatedEvent<TProvider>>,
        IHandle<ProviderDeletedEvent<TProvider>>
        where TProviderDefinition : ProviderDefinition, new()
        where TProvider : IProvider
        where TProviderResource : ProviderResource<TProviderResource>, new()
        where TBulkProviderResource : ProviderBulkResource<TBulkProviderResource>, new()
    {
        private readonly IProviderFactory<TProvider, TProviderDefinition> _providerFactory;
        private readonly ProviderResourceMapper<TProviderResource, TProviderDefinition> _resourceMapper;
        private readonly ProviderBulkResourceMapper<TBulkProviderResource, TProviderDefinition> _bulkResourceMapper;

        protected ProviderControllerBase(IBroadcastSignalRMessage signalRBroadcaster,
            IProviderFactory<TProvider,
            TProviderDefinition> providerFactory,
            string resource,
            ProviderResourceMapper<TProviderResource, TProviderDefinition> resourceMapper,
            ProviderBulkResourceMapper<TBulkProviderResource, TProviderDefinition> bulkResourceMapper)
            : base(signalRBroadcaster)
        {
            _providerFactory = providerFactory;
            _resourceMapper = resourceMapper;
            _bulkResourceMapper = bulkResourceMapper;

            SharedValidator.RuleFor(c => c.Name).NotEmpty();
            SharedValidator.RuleFor(c => c.Name)
                           .Must((resource, name) =>
                               !_providerFactory.All().Any(p => p.Name.EqualsIgnoreCase(name) && p.Id != resource.Id) ||
                               (Request.Method == "POST" &&
                                Request.Path.ToString().EndsWith("/indexer", global::System.StringComparison.OrdinalIgnoreCase) &&
                                FindExistingForIdempotentCreate(resource) != null) ||
                               CanAdoptProwlarrUpdate(resource))
                           .WithMessage("Should be unique");
            SharedValidator.RuleFor(c => c.Implementation).NotEmpty();
            SharedValidator.RuleFor(c => c.ConfigContract).NotEmpty();

            PostValidator.RuleFor(c => c.Fields).NotNull();
        }

        // Only manager-specific indexer controllers may implement adoption.
        // Every other provider retains the normal duplicate-name validation.
        protected virtual TProviderDefinition FindExistingForIdempotentCreate(TProviderResource resource)
        {
            return null;
        }

        // A PUT carries both a route ID and a resource ID. The route identifies
        // the target: permit a stale body ID only for an exact existing
        // Prowlarr-managed identity, and do not mutate that existing record.
        protected virtual TProviderDefinition FindExistingForIdempotentUpdate(
            int routeId,
            TProviderResource resource)
        {
            return null;
        }

        private bool CanAdoptProwlarrUpdate(TProviderResource resource)
        {
            return Request.Method == "PUT" &&
                   Request.RouteValues.TryGetValue("id", out var routeIdValue) &&
                   int.TryParse(routeIdValue?.ToString(), out var routeId) &&
                   FindExistingForIdempotentUpdate(routeId, resource) != null;
        }

        // Preserve existing legacy definitions for read/delete compatibility,
        // but never create, update, test or action an excluded implementation.
        protected virtual bool IsSupportedProvider(string implementation)
        {
            return true;
        }

        private void EnsureSupportedProvider(string implementation)
        {
            if (!IsSupportedProvider(implementation))
            {
                throw new BadRequestException("This provider implementation is not supported by Media Vision");
            }
        }

        protected override TProviderResource GetResourceById(int id)
        {
            var definition = _providerFactory.Get(id);
            _providerFactory.SetProviderCharacteristics(definition);

            return _resourceMapper.ToResource(definition);
        }

        [HttpGet]
        [Produces("application/json")]
        public List<TProviderResource> GetAll()
        {
            var providerDefinitions = _providerFactory.All();

            var result = new List<TProviderResource>(providerDefinitions.Count);

            foreach (var definition in providerDefinitions.OrderBy(p => p.ImplementationName))
            {
                _providerFactory.SetProviderCharacteristics(definition);

                result.Add(_resourceMapper.ToResource(definition));
            }

            return result.OrderBy(p => p.Name).ToList();
        }

        [RestPostById]
        [Consumes("application/json")]
        [Produces("application/json")]
        public ActionResult<TProviderResource> CreateProvider([FromBody] TProviderResource providerResource, [FromQuery] bool forceSave = false)
        {
            EnsureSupportedProvider(providerResource.Implementation);

            // Prowlarr can lose its remote-ID mapping after an application
            // migration or a Prowlarr Server URL change. A strict identity
            // match may adopt the existing record without changing any of its
            // settings, including disabled indexers and manager-owned fields.
            var adoptedDefinition = FindExistingForIdempotentCreate(providerResource);
            if (adoptedDefinition != null)
            {
                return Created(adoptedDefinition.Id);
            }

            var providerDefinition = GetDefinition(providerResource, null, true, !forceSave, false);

            if (providerDefinition.Enable)
            {
                Test(providerDefinition, !forceSave);
            }

            providerDefinition = _providerFactory.Create(providerDefinition);

            return Created(providerDefinition.Id);
        }

        [RestPutById]
        [Consumes("application/json")]
        [Produces("application/json")]
        public ActionResult<TProviderResource> UpdateProvider([FromRoute] int id, [FromBody] TProviderResource providerResource, [FromQuery] bool forceSave = false)
        {
            // TODO: Remove fallback to Id from body in next API version bump
            EnsureSupportedProvider(providerResource.Implementation);

            // Prowlarr may PUT the exact existing indexer through a stale
            // remote body-ID. Confirm the route-owned identity and respond
            // successfully without rewriting manager-owned settings/flags.
            var adoptedDefinition = FindExistingForIdempotentUpdate(id, providerResource);
            if (adoptedDefinition != null)
            {
                if (adoptedDefinition.Id != id)
                {
                    NLog.LogManager.GetCurrentClassLogger().Info(
                        "Prowlarr update mapping mismatch: route indexer {0} matches existing indexer {1}; preserving both records and settings",
                        id,
                        adoptedDefinition.Id);
                }

                return Accepted(adoptedDefinition.Id);
            }

            // Prowlarr-owned indexers must never fall through to the ordinary
            // mutable PUT path when identity verification fails. A stale
            // remote mapping or changed API key could otherwise overwrite
            // another route's credential or disabled search flags.
            if (Request.Path.ToString().Contains("/indexer/", global::System.StringComparison.OrdinalIgnoreCase) &&
                ProwlarrIndexerSyncAdoption.IsManagedRequest(providerResource))
            {
                throw new BadRequestException("Prowlarr indexer update identity could not be verified; existing records preserved");
            }

            var existingDefinition = _providerFactory.Find(id) ?? _providerFactory.Find(providerResource.Id);

            if (existingDefinition == null)
            {
                return NotFound();
            }

            var providerDefinition = GetDefinition(providerResource, existingDefinition, true, !forceSave, false);

            // Compare settings separately because they are not serialized with the definition.
            var hasDefinitionChanged = !existingDefinition.Equals(providerDefinition) || !existingDefinition.Settings.Equals(providerDefinition.Settings);

            // Only test existing definitions if it is enabled and forceSave isn't set and the definition has changed.
            if (providerDefinition.Enable && !forceSave && hasDefinitionChanged)
            {
                Test(providerDefinition, true);
            }

            if (hasDefinitionChanged)
            {
                _providerFactory.Update(providerDefinition);
            }

            return Accepted(existingDefinition.Id);
        }

        [HttpPut("bulk")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public virtual ActionResult<TProviderResource> UpdateProvider([FromBody] TBulkProviderResource providerResource)
        {
            if (!providerResource.Ids.Any())
            {
                throw new BadRequestException("ids must be provided");
            }

            var definitionsToUpdate = _providerFactory.Get(providerResource.Ids).ToList();

            foreach (var definition in definitionsToUpdate)
            {
                EnsureSupportedProvider(definition.Implementation);

                _providerFactory.SetProviderCharacteristics(definition);

                if (providerResource.Tags != null)
                {
                    var newTags = providerResource.Tags;
                    var applyTags = providerResource.ApplyTags;

                    switch (applyTags)
                    {
                        case ApplyTags.Add:
                            newTags.ForEach(t => definition.Tags.Add(t));
                            break;
                        case ApplyTags.Remove:
                            newTags.ForEach(t => definition.Tags.Remove(t));
                            break;
                        case ApplyTags.Replace:
                            definition.Tags = new HashSet<int>(newTags);
                            break;
                    }
                }
            }

            _bulkResourceMapper.UpdateModel(providerResource, definitionsToUpdate);

            return Accepted(_providerFactory.Update(definitionsToUpdate).Select(x => _resourceMapper.ToResource(x)));
        }

        private TProviderDefinition GetDefinition(TProviderResource providerResource, TProviderDefinition existingDefinition, bool validate, bool includeWarnings, bool forceValidate)
        {
            var definition = _resourceMapper.ToModel(providerResource, existingDefinition);

            if (validate && (definition.Enable || forceValidate))
            {
                Validate(definition, includeWarnings);
            }

            return definition;
        }

        [RestDeleteById]
        public object DeleteProvider(int id)
        {
            _providerFactory.Delete(id);

            return new { };
        }

        [HttpDelete("bulk")]
        [Consumes("application/json")]
        public virtual object DeleteProviders([FromBody] TBulkProviderResource resource)
        {
            _providerFactory.Delete(resource.Ids);

            return new { };
        }

        [HttpGet("schema")]
        [Produces("application/json")]
        public List<TProviderResource> GetTemplates()
        {
            var defaultDefinitions = _providerFactory.GetDefaultDefinitions()
                                                     .Where(p => IsSupportedProvider(p.Implementation))
                                                     .OrderBy(p => p.ImplementationName)
                                                     .ToList();

            var result = new List<TProviderResource>(defaultDefinitions.Count);

            foreach (var providerDefinition in defaultDefinitions)
            {
                var providerResource = _resourceMapper.ToResource(providerDefinition);
                var presetDefinitions = _providerFactory.GetPresetDefinitions(providerDefinition);

                providerResource.Presets = presetDefinitions
                    .Select(v => _resourceMapper.ToResource(v))
                    .ToList();

                result.Add(providerResource);
            }

            return result;
        }

        [SkipValidation(true, false)]
        [HttpPost("test")]
        [Consumes("application/json")]
        public object Test([FromBody] TProviderResource providerResource, [FromQuery] bool forceTest = false)
        {
            EnsureSupportedProvider(providerResource.Implementation);
            var existingDefinition = providerResource.Id > 0 ? _providerFactory.Find(providerResource.Id) : null;
            var providerDefinition = GetDefinition(providerResource, existingDefinition, true, !forceTest, true);

            Test(providerDefinition, true);

            return "{}";
        }

        [HttpPost("testall")]
        [Produces("application/json")]
        public IActionResult TestAll()
        {
            var providerDefinitions = _providerFactory.All()
                                                      .Where(c => IsSupportedProvider(c.Implementation) && c.Settings.Validate().IsValid && c.Enable)
                                                      .ToList();
            var result = new List<ProviderTestAllResult>();

            foreach (var definition in providerDefinitions)
            {
                var validationFailures = new List<ValidationFailure>();

                validationFailures.AddRange(definition.Settings.Validate().Errors);
                validationFailures.AddRange(_providerFactory.Test(definition).Errors);

                result.Add(new ProviderTestAllResult
                {
                    Id = definition.Id,
                    ValidationFailures = validationFailures
                });
            }

            return result.Any(c => !c.IsValid) ? BadRequest(result) : Ok(result);
        }

        [SkipValidation]
        [HttpPost("action/{name}")]
        [Consumes("application/json")]
        [Produces("application/json")]
        public IActionResult RequestAction([FromRoute] string name, [FromBody] TProviderResource providerResource)
        {
            EnsureSupportedProvider(providerResource.Implementation);
            var existingDefinition = providerResource.Id > 0 ? _providerFactory.Find(providerResource.Id) : null;
            var providerDefinition = GetDefinition(providerResource, existingDefinition, false, false, false);

            var query = Request.Query.ToDictionary(x => x.Key, x => x.Value.ToString());

            var data = _providerFactory.RequestAction(providerDefinition, name, query);

            return Content(data.ToJson(), "application/json");
        }

        [NonAction]
        public virtual void Handle(ProviderAddedEvent<TProvider> message)
        {
            BroadcastResourceChange(ModelAction.Created, message.Definition.Id);
        }

        [NonAction]
        public virtual void Handle(ProviderUpdatedEvent<TProvider> message)
        {
            BroadcastResourceChange(ModelAction.Updated, message.Definition.Id);
        }

        [NonAction]
        public virtual void Handle(ProviderDeletedEvent<TProvider> message)
        {
            BroadcastResourceChange(ModelAction.Deleted, message.ProviderId);
        }

        private void Validate(TProviderDefinition definition, bool includeWarnings)
        {
            var validationResult = definition.Settings.Validate();

            VerifyValidationResult(validationResult, includeWarnings);
        }

        protected virtual void Test(TProviderDefinition definition, bool includeWarnings)
        {
            var validationResult = _providerFactory.Test(definition);

            VerifyValidationResult(validationResult, includeWarnings);
        }

        protected void VerifyValidationResult(ValidationResult validationResult, bool includeWarnings)
        {
            var result = validationResult as MediaVisionValidationResult ?? new MediaVisionValidationResult(validationResult.Errors);

            if (includeWarnings && (!result.IsValid || result.HasWarnings))
            {
                throw new ValidationException(result.Failures);
            }

            if (!result.IsValid)
            {
                throw new ValidationException(result.Errors);
            }
        }
    }
}
