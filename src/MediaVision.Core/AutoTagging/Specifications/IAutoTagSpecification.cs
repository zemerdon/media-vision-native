using MediaVision.Core.Tv;
using MediaVision.Core.Validation;

namespace MediaVision.Core.AutoTagging.Specifications
{
    public interface IAutoTaggingSpecification
    {
        int Order { get; }
        string ImplementationName { get; }
        string Name { get; set; }
        bool Negate { get; set; }
        bool Required { get; set; }
        MediaVisionValidationResult Validate();

        IAutoTaggingSpecification Clone();
        bool IsSatisfiedBy(Series series);
    }
}
