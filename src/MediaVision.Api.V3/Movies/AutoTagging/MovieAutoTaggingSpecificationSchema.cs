using System.Collections.Generic;
using MediaVision.Core.Movies.AutoTagging.Specifications;
using MediaVision.Http.ClientSchema;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies.AutoTagging;

public class MovieAutoTaggingSpecificationSchema : RestResource
{
    public string Name { get; set; }
    public string Implementation { get; set; }
    public string ImplementationName { get; set; }
    public bool Negate { get; set; }
    public bool Required { get; set; }
    public List<Field> Fields { get; set; }
}

public static class MovieAutoTaggingSpecificationSchemaMapper
{
    public static MovieAutoTaggingSpecificationSchema ToSchema(
        this IMovieAutoTaggingSpecification model)
    {
        return new MovieAutoTaggingSpecificationSchema
        {
            Name = model.Name,
            Implementation = model.GetType().Name,
            ImplementationName = model.ImplementationName,
            Negate = model.Negate,
            Required = model.Required,
            Fields = SchemaBuilder.ToSchema(model)
        };
    }
}
