using MediaVision.Core.Validation;

namespace MediaVision.Core.Movies.AutoTagging.Specifications;

public abstract class MovieAutoTaggingSpecificationBase :
    IMovieAutoTaggingSpecification
{
    public abstract int Order { get; }
    public abstract string ImplementationName { get; }

    public string Name { get; set; }
    public bool Negate { get; set; }
    public bool Required { get; set; }

    public IMovieAutoTaggingSpecification Clone()
    {
        return (IMovieAutoTaggingSpecification)MemberwiseClone();
    }

    public abstract MediaVisionValidationResult Validate();

    public bool IsSatisfiedBy(Movie movie)
    {
        var match = IsSatisfiedByWithoutNegate(movie);
        return Negate ? !match : match;
    }

    protected abstract bool IsSatisfiedByWithoutNegate(Movie movie);
}
