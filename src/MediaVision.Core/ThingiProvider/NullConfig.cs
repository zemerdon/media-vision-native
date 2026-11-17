using MediaVision.Core.Validation;

namespace MediaVision.Core.ThingiProvider
{
    public class NullConfig : IProviderConfig
    {
        public static readonly NullConfig Instance = new NullConfig();

        public MediaVisionValidationResult Validate()
        {
            return new MediaVisionValidationResult();
        }
    }
}
