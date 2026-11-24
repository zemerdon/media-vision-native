#pragma warning disable SA1117, SA1500, SA1503, SA1519
using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MediaVision.Common.Http;
using Newtonsoft.Json.Linq;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public interface ITvMazeSeriesImdbCrosswalkLookup
    {
        string GetImdbIdByExactTvdbId(int tvdbId);

        // Read-only third-source cross-check for SkyHook's capped Series
        // search. Requires title, premiere year and canonical TVDb identity.
        bool HasMatchingTvdbIdentity(int tvdbId, string title, int year, string imdbId);
    }

    // Explicit fallback used ONLY when the trusted TVDb provider has no
    // secondary IMDb crosswalk. No title search, no inferred provider IDs.
    public class TvMazeSeriesImdbCrosswalkLookup : ITvMazeSeriesImdbCrosswalkLookup
    {
        private readonly IHttpClient _http;

        public TvMazeSeriesImdbCrosswalkLookup(IHttpClient http)
        {
            _http = http;
        }

        public string GetImdbIdByExactTvdbId(int tvdbId)
        {
            if (tvdbId <= 0) return null;

            try
            {
                var request = new HttpRequestBuilder("https://api.tvmaze.com")
                    .Resource($"lookup/shows?thetvdb={tvdbId.ToString(CultureInfo.InvariantCulture)}")
                    .Accept(HttpAccept.Json)
                    .Build();
                request.AllowAutoRedirect = true;
                request.SuppressHttpError = true;
                request.LogResponseContent = false;
                var response = _http.Get(request);
                if (response.HasHttpError || string.IsNullOrWhiteSpace(response.Content))
                    return null;

                return ParseVerifiedImdbCrosswalk(tvdbId, response.Content);
            }
            catch (Exception)
            {
                // A secondary provider outage never permits guessing,
                // title-based auto-linking or changing canonical identity.
                return null;
            }
        }

        public bool HasMatchingTvdbIdentity(int tvdbId, string title, int year, string imdbId)
        {
            if (tvdbId <= 0 || year < 1800 || string.IsNullOrWhiteSpace(title))
                return false;

            try
            {
                var request = new HttpRequestBuilder("https://api.tvmaze.com")
                    .Resource($"lookup/shows?thetvdb={tvdbId.ToString(CultureInfo.InvariantCulture)}")
                    .Accept(HttpAccept.Json)
                    .Build();
                request.AllowAutoRedirect = true;
                request.SuppressHttpError = true;
                request.LogResponseContent = false;
                var response = _http.Get(request);
                return !response.HasHttpError &&
                       ParseMatchingTvdbIdentity(tvdbId, title, year, imdbId, response.Content);
            }
            catch (Exception)
            {
                // Third-source unavailable is NOT evidence to approve an ID.
                return false;
            }
        }

        public static bool ParseMatchingTvdbIdentity(
            int tvdbId, string title, int year, string imdbId, string content)
        {
            if (tvdbId <= 0 || year < 1800 ||
                string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(content))
                return false;

            try
            {
                var show = JObject.Parse(content);
                if (show["externals"]?["thetvdb"]?.Value<int?>() != tvdbId)
                    return false;

                var reportedTitle = show["name"]?.Value<string>();
                var premiered = show["premiered"]?.Value<string>();
                if (TitleKey(reportedTitle) != TitleKey(title) ||
                    !DateTime.TryParseExact(premiered, "yyyy-MM-dd",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out var firstAir) ||
                    firstAir.Year != year)
                    return false;

                // A missing TVMaze IMDb link is unknown, not a contradiction:
                // a DISTINCT IMDb index and SkyHook cross-ID were already
                // verified before this third-source call.
                var thirdImdb = show["externals"]?["imdb"]?.Value<string>();
                if (!string.IsNullOrWhiteSpace(thirdImdb) &&
                    !string.Equals(Parser.Parser.NormalizeImdbId(thirdImdb),
                        imdbId, StringComparison.OrdinalIgnoreCase))
                    return false;

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string TitleKey(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var deaccented = value.Normalize(NormalizationForm.FormD);
            var withoutMarks = Regex.Replace(deaccented, @"[\u0300-\u036f]", string.Empty);
            return Regex.Replace(withoutMarks.Replace("&", " and "), @"[^\p{L}\p{N}]+", " ")
                .Trim()
                .ToLowerInvariant();
        }

        public static string ParseVerifiedImdbCrosswalk(int requestedTvdbId, string content)
        {
            if (requestedTvdbId <= 0 || string.IsNullOrWhiteSpace(content))
                return null;

            try
            {
                var show = JObject.Parse(content);
                var external = show["externals"];
                var reportedId = external?["thetvdb"]?.Value<int?>();
                if (reportedId != requestedTvdbId)
                    return null;

                var candidate = external?["imdb"]?.Value<string>();
                return Parser.Parser.NormalizeImdbId(candidate);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
