using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace MediaVision.Http.Middleware
{
    public class MovieProwlarrCompatibilityMiddleware
    {
        private static readonly PathString MovieSystemStatusPath = new("/movie/api/v3/system/status");
        private static readonly PathString MovieIndexerPath = new("/movie/api/v3/indexer");
        private static readonly PathString SystemStatusPath = new("/api/v3/system/status");
        private static readonly PathString MovieIndexerApiPath = new("/api/v3/movie/indexer");
        private static readonly PathString SeriesIndexerPath = new("/api/v3/indexer");

        public const string CompatibilityIdentityKey = "MediaVision.ProwlarrCompatibilityIdentity";
        private readonly RequestDelegate _next;

        public MovieProwlarrCompatibilityMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (context.Request.Path.Equals(MovieSystemStatusPath))
            {
                context.Items[CompatibilityIdentityKey] = "radarr";
                context.Request.Path = SystemStatusPath;
            }
            else if (context.Request.Path.StartsWithSegments(MovieIndexerPath, out var remaining))
            {
                context.Items[CompatibilityIdentityKey] = "radarr";
                context.Request.Path = MovieIndexerApiPath.Add(remaining);
            }

            if (!context.Items.ContainsKey(CompatibilityIdentityKey) &&
                (context.Request.Path.Equals(SystemStatusPath) ||
                 context.Request.Path.StartsWithSegments(SeriesIndexerPath)) &&
                context.Request.Headers.UserAgent.ToString().Contains("Prowlarr", System.StringComparison.OrdinalIgnoreCase))
            {
                context.Items[CompatibilityIdentityKey] = "sonarr";
            }

            await _next(context);
        }
    }
}
