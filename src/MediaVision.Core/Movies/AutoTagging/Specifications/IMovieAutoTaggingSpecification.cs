using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.AutoTagging.Specifications;

public interface IMovieAutoTaggingSpecification
{
    int Order { get; }
    string ImplementationName { get; }
    string Name { get; set; }
    bool Negate { get; set; }
    bool Required { get; set; }
    MediaVisionValidationResult Validate();
    IMovieAutoTaggingSpecification Clone();
    bool IsSatisfiedBy(Movie movie);
}
