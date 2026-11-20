using System.Collections.Generic;
using System.Linq;
using System.Net;
using MediaVision.Core.Configuration;
using MediaVision.Core.Configuration.Events;
using MediaVision.Core.Localization;

namespace MediaVision.Core.HealthCheck.Checks
{
    [CheckOn(typeof(ConfigSavedEvent))]
    public class ProxyCheck : HealthCheckBase
    {
        private readonly IConfigService _configService;

        public ProxyCheck(IConfigService configService, ILocalizationService localizationService)
            : base(localizationService)
        {
            _configService = configService;
        }

        public override HealthCheck Check()
        {
            if (!_configService.ProxyEnabled)
            {
                return new HealthCheck(GetType());
            }

            var addresses = Dns.GetHostAddresses(_configService.ProxyHostname);

            if (!addresses.Any())
            {
                return new HealthCheck(GetType(),
                    HealthCheckResult.Error,
                    HealthCheckReason.ProxyResolveIp,
                    _localizationService.GetLocalizedString("ProxyResolveIpHealthCheckMessage", new Dictionary<string, object>
                    {
                        { "proxyHostName", _configService.ProxyHostname }
                    }),
                    "#proxy-failed-resolve-ip");
            }

            // DNS remains a local proxy configuration diagnostic. Do not send
            // unsolicited requests through the user's proxy to an upstream app.
            return new HealthCheck(GetType());
        }
    }
}
