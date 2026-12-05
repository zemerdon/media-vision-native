using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Api.V3.Qualities;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Qualities;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies;

[V3ApiController("movie/qualitydefinition")]
public class MovieQualityDefinitionController :
    RestController<QualityDefinitionResource>
{
    private readonly IMovieQualityDefinitionService _service;
    private readonly IMovieQualityProfileService _qualityProfileService;

    public MovieQualityDefinitionController(
        IMovieQualityDefinitionService service,
        IMovieQualityProfileService qualityProfileService)
    {
        _service = service;
        _qualityProfileService = qualityProfileService;

        SharedValidator.RuleFor(resource => resource.Title).NotEmpty();
        SharedValidator.RuleFor(resource => resource)
            .SetValidator(new QualityDefinitionResourceValidator());
    }

    [RestPutById]
    public ActionResult<QualityDefinitionResource> Update(
        [FromBody] QualityDefinitionResource resource)
    {
        var definition = _service.GetById(resource.Id);
        ApplyResource(definition, resource);
        _service.Update(definition);
        _qualityProfileService.UpdateAllSizeLimits(ToSizeLimit(definition));

        return Accepted(definition.Id);
    }

    protected override QualityDefinitionResource GetResourceById(int id)
    {
        return ToResource(_service.GetById(id));
    }

    [HttpGet]
    public List<QualityDefinitionResource> GetAll()
    {
        return _service.All().Select(ToResource).ToList();
    }

    [HttpPut("update")]
    public object UpdateMany(
        [FromBody] List<QualityDefinitionResource> resources)
    {
        var definitions = resources
            .Select(resource =>
            {
                var definition = _service.GetById(resource.Id);
                ApplyResource(definition, resource);
                return definition;
            })
            .ToList();

        _service.UpdateMany(definitions);
        _qualityProfileService.UpdateAllSizeLimits(
            definitions.Select(ToSizeLimit).ToArray());

        return Accepted(_service.All().Select(ToResource).ToList());
    }

    [HttpGet("limits")]
    public ActionResult<QualityDefinitionLimitsResource> GetLimits()
    {
        return Ok(new QualityDefinitionLimitsResource(
            QualityDefinitionLimits.Min,
            QualityDefinitionLimits.Max));
    }

    private static void ApplyResource(
        MovieQualityDefinition definition,
        QualityDefinitionResource resource)
    {
        definition.Title = resource.Title;
        definition.MinSize = resource.MinSize;
        definition.MaxSize = resource.MaxSize;
        definition.PreferredSize = resource.PreferredSize;
    }

    private static QualityProfileSizeLimit ToSizeLimit(
        MovieQualityDefinition definition)
    {
        return new QualityProfileSizeLimit(
            definition.Quality,
            definition.MinSize,
            definition.MaxSize,
            definition.PreferredSize);
    }

    private static QualityDefinitionResource ToResource(
        MovieQualityDefinition definition)
    {
        return new QualityDefinitionResource
        {
            Id = definition.Id,
            Quality = definition.Quality,
            Title = definition.Title,
            Weight = definition.Weight,
            MinSize = definition.MinSize,
            MaxSize = definition.MaxSize,
            PreferredSize = definition.PreferredSize
        };
    }
}
