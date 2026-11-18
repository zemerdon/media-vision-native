using MediaVision.Core.Validation;

namespace MediaVision.Core.ThingiProvider
{
    public interface IProviderConfig
    {
        MediaVisionValidationResult Validate();
    }
}
