#pragma warning disable SA1117, SA1500, SA1503, SA1519
using System;
using System.Globalization;
using MediaVision.Common.Http;
using Newtonsoft.Json.Linq;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public interface ITvMazeSeriesImdbCrosswalkLookup
    {
        string GetImdbIdByExactTvdbId(int tvdbId);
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
