using MediaVision.Core.Authentication;
using MediaVision.Core.Configuration;
using MediaVision.Core.Configuration.Events;
using MediaVision.Core.Lifecycle;
using MediaVision.Core.Localization;
using NLog;

namespace MediaVision.Core.HealthCheck.Checks
{
    [CheckOn(typeof(ApplicationStartedEvent))]
    [CheckOn(typeof(ConfigFileSavedEvent))]
    public class AllowedHostsCheck : HealthCheckBase
    {
        private readonly IConfigFileProvider _configFileProvider;
        private readonly Logger _logger;

        public AllowedHostsCheck(IConfigFileProvider configFileProvider, ILocalizationService localizationService, Logger logger)
            : base(localizationService)
        {
            _configFileProvider = configFileProvider;
            _logger = logger;
        }

        public override HealthCheck Check()
        {
            var allowedHosts = AllowedHostsParser.Parse(_configFileProvider.AllowedHosts);

            if (allowedHosts.Count > 0 && !allowedHosts.Contains("*"))
            {
                return new HealthCheck(GetType());
            }

            if (_configFileProvider.AuthenticationRequired != AuthenticationRequiredType.Enabled)
            {
                _logger.Warn("Allowed Hosts is not configured, requests for any hostname will be accepted. You can set this via settings or the config file");

                return new HealthCheck(GetType(),
                    HealthCheckResult.Warning,
                    HealthCheckReason.AllowedHostsNotConfigured,
                    _localizationService.GetLocalizedString("AllowedHostsNotConfiguredHealthCheckMessage"),
                    "#allowed-hosts-not-configured");
            }

            return new HealthCheck(GetType());
        }
    }
}
