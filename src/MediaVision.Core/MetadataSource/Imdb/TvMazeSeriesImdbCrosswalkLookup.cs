#pragma warning disable SA1117, SA1500, SA1503, SA1519
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using MediaVision.Common.Http;
using Newtonsoft.Json.Linq;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public interface ITvMazeSeriesImdbCrosswalkLookup
    {
        string GetImdbIdByExactTvdbId(int tvdbId);
        TvMazeSeriesIdentityEvidence GetIdentity(int tvdbId) => null;
        IReadOnlyList<TvMazeSeriesIdentityEvidence> SearchImportIdentities(string title) => null;

        // Read-only third-source cross-check for SkyHook's capped Series
        // search. Requires title, premiere year and canonical TVDb identity.
        bool HasMatchingTvdbIdentity(int tvdbId, string title, int year, string imdbId);
    }

    public class TvMazeSeriesIdentityEvidence
    {
        public int TvdbId { get; set; }
        public string ImdbId { get; set; }
        public string Title { get; set; }
        public int? Year { get; set; }
        public string FailureReason { get; set; }
    }

    // Series-only supplementary discovery. Never supplies primary metadata
    // or an inferred identity; the import engine corroborates actual links.
    public class TvMazeSeriesImdbCrosswalkLookup : ITvMazeSeriesImdbCrosswalkLookup
    {
        private readonly IHttpClient _http;
        private readonly ISeriesMetadataPreferencesService _preferences;

        public TvMazeSeriesImdbCrosswalkLookup(IHttpClient http, ISeriesMetadataPreferencesService preferences)
        {
            _http = http;
            _preferences = preferences;
        }

        public string GetImdbIdByExactTvdbId(int tvdbId)
        {
            if (tvdbId <= 0 || !_preferences.Get().TvMazeEnabled) return null;

            try
            {
                var request = new HttpRequestBuilder("https://api.tvmaze.com")
                    .Resource($"lookup/shows?thetvdb={tvdbId.ToString(CultureInfo.InvariantCulture)}")
                    .Accept(HttpAccept.Json)
                    .WithRateLimit(0.6)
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

        public TvMazeSeriesIdentityEvidence GetIdentity(int tvdbId)
        {
            if (tvdbId <= 0 || !_preferences.Get().TvMazeEnabled)
            {
                return null;
            }

            try
            {
                var request = new HttpRequestBuilder("https://api.tvmaze.com")
                    .Resource($"lookup/shows?thetvdb={tvdbId.ToString(CultureInfo.InvariantCulture)}")
                    .Accept(HttpAccept.Json)
                    .WithRateLimit(0.6)
                    .Build();
                request.RequestTimeout = TimeSpan.FromSeconds(8);
                request.AllowAutoRedirect = true;
                request.SuppressHttpError = true;
                request.LogResponseContent = false;
                var response = _http.Get(request);
                if (response.HasHttpError)
                {
                    if (response.StatusCode == HttpStatusCode.NotFound)
                    {
                        return null;
                    }

                    return new TvMazeSeriesIdentityEvidence
                    {
                        TvdbId = tvdbId,
                        FailureReason = response.StatusCode == HttpStatusCode.TooManyRequests
                            ? "provider_rate_limited" : "provider_unavailable"
                    };
                }

                var show = JObject.Parse(response.Content);
                if (show["externals"]?["thetvdb"]?.Value<int?>() != tvdbId)
                {
                    return null;
                }

                var premiered = show["premiered"]?.Value<string>();
                var hasDate = DateTime.TryParseExact(premiered, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var firstAir);
                return new TvMazeSeriesIdentityEvidence
                {
                    TvdbId = tvdbId,
                    Title = show["name"]?.Value<string>(),
                    Year = hasDate ? firstAir.Year : null,
                    ImdbId = show["externals"]?["imdb"]?.Value<string>()
                };
            }
            catch (Exception ex)
            {
                return new TvMazeSeriesIdentityEvidence
                {
                    TvdbId = tvdbId,
                    FailureReason = ex is TooManyRequestsException
                        ? "provider_rate_limited" : "provider_unavailable"
                };
            }
        }

        public IReadOnlyList<TvMazeSeriesIdentityEvidence> SearchImportIdentities(string title)
        {
            if (!_preferences.Get().TvMazeEnabled || string.IsNullOrWhiteSpace(title) || title.Length > 120)
            {
                return null;
            }

            try
            {
                var request = new HttpRequestBuilder("https://api.tvmaze.com")
                    .Resource("search/shows")
                    .AddQueryParam("q", title)
                    .Accept(HttpAccept.Json)
                    .WithRateLimit(0.6)
                    .Build();
                request.RequestTimeout = TimeSpan.FromSeconds(8);
                request.SuppressHttpError = true;
                request.LogResponseContent = false;
                var response = _http.Get(request);
                return response.HasHttpError ? null : ParseImportIdentities(response.Content);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static IReadOnlyList<TvMazeSeriesIdentityEvidence> ParseImportIdentities(string content)
        {
            try
            {
                var page = JArray.Parse(content);

                // Ranked, bounded search, not a complete catalogue.
                if (page.Count >= 10)
                {
                    return null;
                }

                var result = new List<TvMazeSeriesIdentityEvidence>();
                foreach (var item in page)
                {
                    var show = item["show"];
                    var name = show?["name"]?.Value<string>();
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        return null;
                    }

                    var premiered = show["premiered"]?.Value<string>();
                    var known = DateTime.TryParseExact(premiered, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date);
                    result.Add(new TvMazeSeriesIdentityEvidence
                    {
                        TvdbId = show["externals"]?["thetvdb"]?.Value<int?>() ?? 0,
                        ImdbId = show["externals"]?["imdb"]?.Value<string>(),
                        Title = name,
                        Year = known ? date.Year : null
                    });
                }

                return result;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public bool HasMatchingTvdbIdentity(int tvdbId, string title, int year, string imdbId)
        {
            if (tvdbId <= 0 || year < 1800 || string.IsNullOrWhiteSpace(title) ||
                !_preferences.Get().TvMazeEnabled)
                return false;

            try
            {
                var request = new HttpRequestBuilder("https://api.tvmaze.com")
                    .Resource($"lookup/shows?thetvdb={tvdbId.ToString(CultureInfo.InvariantCulture)}")
                    .Accept(HttpAccept.Json)
                    .WithRateLimit(0.6)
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
                var reportedKey = TitleKey(reportedTitle, year);
                var requestedKey = TitleKey(title, year);
                if (string.IsNullOrEmpty(reportedKey) ||
                    string.IsNullOrEmpty(requestedKey) ||
                    reportedKey != requestedKey ||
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

        private static string TitleKey(string value, int year)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            // Providers may decorate the same title with its premiere year.
            // Only remove a balanced, explicit suffix agreeing with the
            // already-known year; never strip numeric words inside titles
            // or ignore a contradictory provider year label.
            var label = Regex.Match(value.Trim(),
                @"\s+(?:\((?<year>\d{4})\)|\[(?<year>\d{4})\])$");
            if (label.Success)
            {
                if (!int.TryParse(label.Groups["year"].Value, out var labelledYear) ||
                    labelledYear != year)
                    return string.Empty;

                value = value.Trim()[..label.Index];
            }

            return TitleSearchNormalizer.NormalizeQuery(value).ToLowerInvariant();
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
