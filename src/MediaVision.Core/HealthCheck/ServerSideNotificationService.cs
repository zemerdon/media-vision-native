using MediaVision.Core.Localization;

namespace MediaVision.Core.HealthCheck
{
    // Inherited upstream notifications are retired. Release notifications
    // must come from a separately authorized Media Vision-owned source.
    public class ServerSideNotificationService : HealthCheckBase
    {
        public ServerSideNotificationService(ILocalizationService localizationService)
            : base(localizationService)
        {
        }

        public override HealthCheck Check()
        {
            return new HealthCheck(GetType());
        }
    }
}
