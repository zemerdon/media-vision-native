using MediaVision.Core.Validation;

namespace MediaVision.Core.CustomFormats
{
    public interface IMovieOnlyCustomFormatSpecification
    {
    }

    public interface ICustomFormatSpecification
    {
        int Order { get; }
        string InfoLink { get; }
        string ImplementationName { get; }
        string Name { get; set; }
        bool Negate { get; set; }
        bool Required { get; set; }

        MediaVisionValidationResult Validate();

        ICustomFormatSpecification Clone();
        bool IsSatisfiedBy(CustomFormatInput input);
    }
}
