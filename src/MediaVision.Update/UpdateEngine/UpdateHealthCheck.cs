using System;
using System.Net.Http;
using System.Threading;
using System.Xml.Linq;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using NLog;

namespace MediaVision.Update.UpdateEngine
{
    public interface IUpdateHealthCheck
    {
        bool WaitForHealthy(TimeSpan timeout);
    }

    public class UpdateHealthCheck : IUpdateHealthCheck
    {
        private readonly IAppFolderInfo _appFolderInfo;
        private readonly Logger _logger;

        public UpdateHealthCheck(IAppFolderInfo appFolderInfo, Logger logger)
        {
            _appFolderInfo = appFolderInfo;
            _logger = logger;
        }

        public bool WaitForHealthy(TimeSpan timeout)
        {
            Uri pingUri;

            try
            {
                pingUri = GetPingUri();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Unable to determine Media Vision health endpoint.");
                return false;
            }

            using var handler = new HttpClientHandler
            {
                CheckCertificateRevocationList = true,
                ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };
            using var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(2)
            };

            var deadline = DateTime.UtcNow + timeout;

            do
            {
                try
                {
                    using var response = client.GetAsync(pingUri).GetAwaiter().GetResult();

                    if (response.IsSuccessStatusCode)
                    {
                        _logger.Info("Media Vision health check succeeded at {0}", pingUri);
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    _logger.Debug(ex, "Media Vision health check has not succeeded yet.");
                }

                if (DateTime.UtcNow >= deadline)
                {
                    break;
                }

                Thread.Sleep(1000);
            }
            while (true);

            _logger.Error("Media Vision did not become healthy at {0} within {1} seconds.", pingUri, timeout.TotalSeconds);
            return false;
        }

        public Uri GetPingUri()
        {
            var config = XDocument.Load(_appFolderInfo.GetConfigPath());
            var root = config.Root ?? throw new InvalidOperationException("Media Vision config.xml has no root element.");

            var enableSsl = bool.TryParse(root.Element("EnableSsl")?.Value, out var ssl) && ssl;
            var defaultPort = enableSsl ? 9898 : 8989;
            var portElement = enableSsl ? "SslPort" : "Port";
            var port = int.TryParse(root.Element(portElement)?.Value, out var configuredPort)
                ? configuredPort
                : defaultPort;

            var bindAddress = root.Element("BindAddress")?.Value?.Trim();

            if (string.IsNullOrWhiteSpace(bindAddress) ||
                bindAddress == "*" ||
                bindAddress == "0.0.0.0" ||
                bindAddress == "::" ||
                bindAddress == "[::]")
            {
                bindAddress = "127.0.0.1";
            }

            var urlBase = root.Element("UrlBase")?.Value?.Trim().Trim('/');
            var path = string.IsNullOrWhiteSpace(urlBase)
                ? "/ping"
                : $"/{urlBase}/ping";

            return new UriBuilder(
                enableSsl ? Uri.UriSchemeHttps : Uri.UriSchemeHttp,
                bindAddress,
                port,
                path).Uri;
        }
    }
}
