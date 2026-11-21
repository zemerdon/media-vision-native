using MediaVision.Core.Localization;

namespace MediaVision.Core.HealthCheck.Checks
{
    // Retained as a no-op for older health-check registrations. Media Vision
    // does not query an inherited upstream application for its system clock.
    public class SystemTimeCheck : HealthCheckBase
    {
        public SystemTimeCheck(ILocalizationService localizationService)
            : base(localizationService)
        {
        }

        public override HealthCheck Check()
        {
            return new HealthCheck(GetType());
        }
    }
}
