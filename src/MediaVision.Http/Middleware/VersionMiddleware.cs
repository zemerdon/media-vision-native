using System.Threading.Tasks;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Http.Extensions;
using Microsoft.AspNetCore.Http;

namespace MediaVision.Http.Middleware
{
    public class VersionMiddleware
    {
        private const string VERSIONHEADER = "X-Application-Version";

        private readonly RequestDelegate _next;
        private readonly string _version;

        public VersionMiddleware(RequestDelegate next)
        {
            _next = next;
            _version = BuildInfo.Version.ToString();
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (context.Request.IsApiRequest() && !context.Response.Headers.ContainsKey(VERSIONHEADER))
            {
                var version = _version;

                if (context.Items.TryGetValue(MovieProwlarrCompatibilityMiddleware.CompatibilityIdentityKey, out var identity))
                {
                    if (identity?.ToString() == "radarr")
                    {
                        version = "5.0.0.0";
                    }
                    else if (identity?.ToString() == "sonarr")
                    {
                        version = "4.0.0.0";
                    }
                }

                context.Response.Headers[VERSIONHEADER] = version;
            }

            await _next(context);
        }
    }
}
