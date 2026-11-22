using System;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace MediaVision.Http.Middleware
{
    /// <summary>
    /// Narrow, authenticated Bazarr-facing Sonarr/Radarr compatibility routes.
    /// Bazarr configures the two base URLs separately at the SAME Media Vision
    /// host/port. No native API routes or operational manager configuration
    /// are modified, and unrelated actions are never forwarded.
    /// </summary>
    public sealed class BazarrCompatibilityMiddleware
    {
        private static readonly PathString SeriesBase = new("/bazarr/sonarr");
        private static readonly PathString MoviesBase = new("/bazarr/radarr");
        private readonly RequestDelegate _next;

        public BazarrCompatibilityMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            string manager = null;
            string suffix;
            if (context.Request.Path.StartsWithSegments(SeriesBase, out var seriesPath))
            {
                manager = "sonarr";
                suffix = seriesPath.Value ?? string.Empty;
            }
            else if (context.Request.Path.StartsWithSegments(MoviesBase, out var moviePath))
            {
                manager = "radarr";
                suffix = moviePath.Value ?? string.Empty;
            }
            else
            {
                await _next(context);
                return;
            }

            var mapped = Map(manager, suffix, context.Request.Method);
            if (mapped == null)
            {
                // Fail closed: never turn a Bazarr base URL into an alternate
                // route to arbitrary Media Vision administrative APIs.
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            context.Items[MovieProwlarrCompatibilityMiddleware.CompatibilityIdentityKey] = manager;
            context.Request.Path = new PathString(mapped);
            await _next(context);
        }

        public static string Map(string manager, string suffix, string method)
        {
            if (manager != "sonarr" && manager != "radarr")
            {
                return null;
            }

            var isGet = string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase);
            var isPost = string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase);

            if ((Equal(suffix, "/signalr/messages") && isGet) ||
                (Equal(suffix, "/signalr/messages/negotiate") && isPost))
            {
                return suffix;
            }

            if (isGet && (Equal(suffix, "/api/system/status") ||
                          Equal(suffix, "/api/v3/system/status")))
            {
                return "/api/v3/system/status";
            }

            if (!suffix.StartsWith("/api/v3/", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var parts = suffix[8..].TrimEnd('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0 || parts.Length > 2)
            {
                return null;
            }

            var resource = parts[0].ToLowerInvariant();
            if (parts.Length == 2 && (!int.TryParse(
                parts[1],
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var id) || id <= 0))
            {
                return null;
            }

            if (resource == "command" && parts.Length == 1 && isPost)
            {
                return manager == "sonarr"
                    ? "/api/v3/bazarr/sonarr/command"
                    : "/api/v3/bazarr/radarr/command";
            }

            if (!isGet)
            {
                return null;
            }

            // Bazarr uses the existing read-only filesystem browser when
            // choosing path mappings. This uses shared filesystem infrastructure
            // only; no Series/Movie operational setting or root-folder fallback.
            if (resource == "filesystem" && parts.Length == 1)
            {
                return "/api/v3/filesystem";
            }

            string target = null;
            if (manager == "sonarr")
            {
                target = resource switch
                {
                    "series" => "bazarr/series",
                    "episode" => "episode",
                    "episodefile" => "episodefile",
                    "rootfolder" => "rootfolder",
                    "tag" => "tag",
                    "history" => "history",
                    "languageprofile" => "languageprofile",
                    _ => null
                };
            }
            else
            {
                target = resource switch
                {
                    "movie" => "bazarr/movie",
                    "moviefile" => "moviefile",
                    "rootfolder" => "movie/rootfolder",
                    "tag" => "movie/tag",
                    "qualityprofile" => "movie/qualityprofile",
                    "history" => "bazarr/movie-history",
                    _ => null
                };
            }

            if (target == null)
            {
                return null;
            }

            return "/api/v3/" + target + (parts.Length == 2 ? "/" + parts[1] : string.Empty);
        }

        private static bool Equal(string left, string right) =>
            string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }
}
