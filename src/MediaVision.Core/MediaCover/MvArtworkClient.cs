#pragma warning disable SA1503, SA1501, SA1519, SA1107, SA1513
#pragma warning disable SA1117, SA1515
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using MediaVision.Common.Http;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.Movies;
using MediaVision.Core.Tv;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NLog;

namespace MediaVision.Core.MediaCover
{
    public sealed class MvArtworkImage
    {
        public byte[] Bytes { get; init; }
        public string MimeType { get; init; }
    }

    // Titles are presentation labels from each user's own library, never
    // trusted as metadata identity or as a reason to download posters.
    public sealed record MvArtworkTitle(int Id, string Title);
    public sealed record MvArtworkIdentity(string Entity, int LibraryId, int Season);
    public sealed record MvArtworkSyncState(int RequestId, bool AutoSync,
                                           int StopId = 0, int RequestedId = -1, string StopAt = null);
    public sealed record MvArtworkProgress(string RunId, int RequestId,
                                          string State, string Stage,
                                          int Processed, int Total, int Failures,
                                          DateTime StartedAt);

    public interface IMvArtworkClient
    {
        bool SeriesSelected { get; }
        bool MoviesSelected { get; }
        bool RegisterSeries(Series series);
        bool RegisterSeason(Series series, Season season);
        bool RegisterMovie(Movie movie);
        bool BackfillTitles(string manager, IReadOnlyList<MvArtworkTitle> titles);
        MvArtworkSyncState GetLibrarySyncState(string manager);
        bool PublishLibrarySnapshot(string manager, IReadOnlyList<MvArtworkIdentity> items);
        // Backward-compatible default implementation for older test/add-on clients.
        bool PublishLibrarySnapshotForRequest(string manager, IReadOnlyList<MvArtworkIdentity> items,
                                              int requestId) => PublishLibrarySnapshot(manager, items);
        bool PublishLibraryProgress(string manager, MvArtworkProgress progress) => false;

        // Read-only manager-scoped poster cache inventory; null means unknown,
        // not an empty cache. Must never cross-fallback to the other manager.
        IReadOnlyCollection<int> CachedPosterIds(string manager);
        MvArtworkImage Image(string manager, string entity, int id, int season = -1);
    }

    // Artwork is strictly an OPTIONAL presentation cache. Use the manager's
    // own existing mv-api connection and key; never borrow the other manager's
    // settings, contact arbitrary artwork endpoints, or mutate library media.
    public class MvArtworkClient : IMvArtworkClient
    {
        private const int MaxPosterBytes = 12 * 1024 * 1024;
        private readonly IHttpClient _http;
        private readonly SeriesImdbMetadataServiceSettings _seriesSettings;
        private readonly MovieImdbMetadataServiceSettings _movieSettings;
        private readonly ISeriesMetadataPreferencesService _seriesPreferences;
        private readonly IMovieMetadataPreferencesService _moviePreferences;
        private readonly Logger _logger;

        public MvArtworkClient(IHttpClient http,
                               SeriesImdbMetadataServiceSettings seriesSettings,
                               MovieImdbMetadataServiceSettings movieSettings,
                               ISeriesMetadataPreferencesService seriesPreferences,
                               IMovieMetadataPreferencesService moviePreferences,
                               Logger logger)
        {
            _http = http;
            _seriesSettings = seriesSettings;
            _movieSettings = movieSettings;
            _seriesPreferences = seriesPreferences;
            _moviePreferences = moviePreferences;
            _logger = logger;
        }

        public bool SeriesSelected => _seriesPreferences.Get().ImdbArtworkSource == "mvartwork";
        public bool MoviesSelected => _moviePreferences.Get().ArtworkSource == "mvartwork";

        public bool RegisterSeries(Series series)
        {
            return series != null && series.Id > 0 && SeriesSelected &&
                   Register("series", "series", series.Id, -1,
                       series.ImdbId, series.TvdbId, series.TmdbId, Poster(series.Images), series.Title);
        }

        public bool RegisterSeason(Series series, Season season)
        {
            return series != null && series.Id > 0 && season != null &&
                   season.SeasonNumber >= 0 && SeriesSelected &&
                   Register("series", "season", series.Id, season.SeasonNumber,
                       series.ImdbId, series.TvdbId, series.TmdbId, Poster(season.Images), series.Title);
        }

        public bool RegisterMovie(Movie movie)
        {
            return movie != null && movie.Id > 0 && MoviesSelected &&
                   Register("movie", "movie", movie.Id, -1,
                       movie.ImdbId, 0, movie.TmdbId, Poster(movie.Images), movie.Title);
        }

        public bool BackfillTitles(string manager, IReadOnlyList<MvArtworkTitle> titles)
        {
            if (titles == null || titles.Count == 0 || titles.Count > 200 ||
                (manager != "series" && manager != "movie") ||
                (manager == "series" && !SeriesSelected) ||
                (manager == "movie" && !MoviesSelected) ||
                titles.Any(item => item == null || item.Id <= 0 ||
                  string.IsNullOrWhiteSpace(item.Title) || item.Title.Length > 300 ||
                  item.Title.Any(char.IsControl)) ||
                !TryGetConnection(manager, out var url, out var key))
            {
                return false;
            }

            // Only the independently configured manager credential is sent.
            // The component accepts names for EXISTING local IDs, without
            // adding media, files, posters or download jobs.
            var body = JsonConvert.SerializeObject(new
            {
                manager,
                titles = titles.Select(item => new
                {
                    library_id = item.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    title = item.Title.Trim()
                })
            });

            try
            {
                var request = BuildRequest(url, key, "api/v1/artwork/titles");
                request.Method = System.Net.Http.HttpMethod.Post;
                request.Headers.ContentType = "application/json";
                request.ContentData = Encoding.UTF8.GetBytes(body);
                return _http.Post(request).StatusCode == HttpStatusCode.OK;
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Optional {0} artwork title-only sync unavailable", manager);
                return false;
            }
        }

        public MvArtworkSyncState GetLibrarySyncState(string manager)
        {
            if (manager is not ("series" or "movie") ||
                !TryGetConnection(manager, out var url, out var key))
                return null;
            try
            {
                var request = BuildRequest(url, key, "api/v1/artwork/library/status");
                request.SuppressHttpError = true;
                var response = _http.Get(request);
                if (response.StatusCode != HttpStatusCode.OK || response.ResponseData == null)
                    return null;
                var info = JObject.Parse(Encoding.UTF8.GetString(response.ResponseData));
                var requestId = (int?)info["requestId"] ?? 0;
                return new MvArtworkSyncState(
                    requestId, (bool?)info["autoSync"] ?? false,
                    (int?)info["stopId"] ?? 0,
                    (int?)info["requested"]?[manager] ?? requestId,
                    (string)info["stopAt"]);
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Optional MVArtwork library sync state unavailable.");
                return null;
            }
        }

        public bool PublishLibrarySnapshot(string manager, IReadOnlyList<MvArtworkIdentity> items)
        {
            return PublishLibrarySnapshotForRequest(manager, items, 0);
        }

        public bool PublishLibrarySnapshotForRequest(string manager,
                                                     IReadOnlyList<MvArtworkIdentity> items,
                                                     int requestId)
        {
            if (manager is not ("series" or "movie") || items == null ||
                items.Count < 1 || items.Count > 50000 || requestId < 0 ||
                !TryGetConnection(manager, out var url, out var key))
                return false;
            var records = items.Select(item => new
            {
                entity = item.Entity,
                library_id = item.LibraryId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                season = item.Season
            }).ToList();
            try
            {
                var body = JsonConvert.SerializeObject(new
                {
                    manager,
                    complete = true,
                    requestId,
                    records
                });
                var request = BuildRequest(url, key, "api/v1/artwork/library/snapshot");
                request.Method = System.Net.Http.HttpMethod.Post;
                request.Headers.ContentType = "application/json";
                request.ContentData = Encoding.UTF8.GetBytes(body);
                request.RequestTimeout = TimeSpan.FromSeconds(20);
                return _http.Post(request).StatusCode == HttpStatusCode.OK;
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Optional MVArtwork complete library snapshot unavailable.");
                return false;
            }
        }

        public bool PublishLibraryProgress(string manager, MvArtworkProgress progress)
        {
            if (manager is not ("series" or "movie") || progress == null ||
                progress.RequestId < 0 || progress.Processed < 0 ||
                progress.Total < progress.Processed || progress.Total > 50000 ||
                !TryGetConnection(manager, out var url, out var key))
                return false;
            try
            {
                var body = JsonConvert.SerializeObject(new
                {
                    manager,
                    runId = progress.RunId,
                    requestId = progress.RequestId,
                    state = progress.State,
                    stage = progress.Stage,
                    processed = progress.Processed,
                    total = progress.Total,
                    failures = progress.Failures,
                    startedAt = progress.StartedAt.ToString("o",
                        System.Globalization.CultureInfo.InvariantCulture)
                });
                var request = BuildRequest(url, key, "api/v1/artwork/library/progress");
                request.Method = System.Net.Http.HttpMethod.Post;
                request.Headers.ContentType = "application/json";
                request.ContentData = Encoding.UTF8.GetBytes(body);
                request.RequestTimeout = TimeSpan.FromSeconds(10);
                return _http.Post(request).StatusCode == HttpStatusCode.OK;
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Optional {0} MVArtwork progress reporting unavailable.", manager);
                return false;
            }
        }

        private static string Poster(System.Collections.Generic.IEnumerable<MediaCover> covers)
        {
            // Use the metadata provider's already selected poster. Do not
            // invent title/ID matches or accept untrusted URLs from another host.
            var url = covers?.FirstOrDefault(cover => cover.CoverType == MediaCoverTypes.Poster)?.RemoteUrl;
            return SafePosterUrl(url) ? url : null;
        }

        public static bool SafePosterUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps ||
                !string.IsNullOrEmpty(uri.UserInfo) ||
                !string.IsNullOrEmpty(uri.Fragment) ||
                (uri.Port != 443))
            {
                return false;
            }

            return uri.Host is "artworks.thetvdb.com" or "images.thetvdb.com" or
                "thetvdb.com" or "www.thetvdb.com" or "image.tmdb.org";
        }

        private bool Register(string manager, string entity, int id, int season,
                              string imdb, int tvdb, int tmdb, string poster, string title)
        {
            if (!TryGetConnection(manager, out var url, out var key))
            {
                return false;
            }

            var body = JsonConvert.SerializeObject(new
            {
                manager,
                entity,
                library_id = id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                season,
                imdb_id = ValidImdb(imdb),
                tvdb_id = tvdb > 0 ? tvdb.ToString(System.Globalization.CultureInfo.InvariantCulture) : null,
                tmdb_id = tmdb > 0 ? tmdb.ToString(System.Globalization.CultureInfo.InvariantCulture) : null,
                source_url = poster,
                title
            });

            try
            {
                var req = BuildRequest(url, key, "api/v1/artwork/items");
                req.RequestTimeout = TimeSpan.FromSeconds(30);
                req.Method = System.Net.Http.HttpMethod.Post;
                req.Headers.ContentType = "application/json";
                req.ContentData = Encoding.UTF8.GetBytes(body);
                var response = _http.Post(req);
                return response.StatusCode == HttpStatusCode.OK;
            }
            catch (Exception e)
            {
                // Optional cache failure never prevents library imports,
                // refreshes, monitoring changes, or the normal image renderer.
                _logger.Debug(e, "Optional {0} MVArtwork registration unavailable for {1}/{2}",
                    manager, entity, id);
                return false;
            }
        }

        public IReadOnlyCollection<int> CachedPosterIds(string manager)
        {
            if ((manager == "series" && !SeriesSelected) ||
                (manager == "movie" && !MoviesSelected) ||
                (manager != "series" && manager != "movie"))
            {
                return Array.Empty<int>();
            }

            if (!TryGetConnection(manager, out var url, out var key))
            {
                return null;
            }

            try
            {
                var result = new HashSet<int>();
                var entity = manager == "series" ? "series" : "movie";
                for (var offset = 0; offset <= 1000000; offset += 100)
                {
                    var resource = $"api/v1/artwork/items?manager={manager}&entity={entity}&status=cached&limit=100&offset={offset}";
                    var req = BuildRequest(url, key, resource);
                    req.SuppressHttpError = true;
                    var response = _http.Get(req);
                    if (response.StatusCode != HttpStatusCode.OK || response.ResponseData == null)
                    {
                        return null;
                    }

                    var page = JObject.Parse(Encoding.UTF8.GetString(response.ResponseData));
                    if (page["items"] is not JArray items || page["hasMore"]?.Type != JTokenType.Boolean)
                    {
                        return null;
                    }

                    foreach (var row in items.OfType<JObject>())
                    {
                        if (row.Value<string>("manager") != manager ||
                            row.Value<string>("entity") != entity ||
                            !int.TryParse(row.Value<string>("library_id"), out var libraryId) ||
                            libraryId <= 0 || row.Value<string>("sha256") is null)
                        {
                            return null;
                        }

                        result.Add(libraryId);
                    }

                    if (!page.Value<bool>("hasMore"))
                    {
                        return result.ToList();
                    }

                    if (items.Count != 100)
                    {
                        return null; // Reject a changing or malformed page.
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Optional {0} cached poster inventory unavailable", manager);
            }

            return null;
        }

        public MvArtworkImage Image(string manager, string entity, int id, int season = -1)
        {
            if (id <= 0 || (manager != "series" && manager != "movie") ||
                (manager == "series" && entity is not ("series" or "season")) ||
                (manager == "movie" && entity != "movie") ||
                (entity == "season" && season < 0) ||
                (entity != "season" && season != -1) ||
                (manager == "series" && !SeriesSelected) ||
                (manager == "movie" && !MoviesSelected) ||
                !TryGetConnection(manager, out var url, out var key))
            {
                return null;
            }

            try
            {
                var resource = $"api/v1/artwork/image/{manager}/{entity}/{id}/{season}";
                var req = BuildRequest(url, key, resource);
                req.SuppressHttpError = true;
                req.AllowAutoRedirect = false;
                var response = _http.Get(req);
                var bytes = response.ResponseData;
                if (response.StatusCode != HttpStatusCode.OK ||
                    bytes == null || bytes.Length == 0 || bytes.Length > MaxPosterBytes)
                {
                    return null;
                }

                var mime = GetVerifiedImageMime(bytes);
                return mime == null ? null : new MvArtworkImage { Bytes = bytes, MimeType = mime };
            }
            catch (Exception e)
            {
                _logger.Debug(e, "Optional {0} MVArtwork image unavailable for {1}/{2}",
                    manager, entity, id);
                return null;
            }
        }

        private static string GetVerifiedImageMime(byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff)
            {
                return "image/jpeg";
            }

            if (bytes.Length >= 8 &&
                bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4e &&
                bytes[3] == 0x47 && bytes[4] == 0x0d && bytes[5] == 0x0a)
            {
                return "image/png";
            }

            if (bytes.Length >= 12 && Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" &&
                Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP")
            {
                return "image/webp";
            }

            return null;
        }

        private bool TryGetConnection(string manager, out string url, out string key)
        {
            var series = manager == "series";
            url = series ? _seriesSettings.BaseUrl : _movieSettings.BaseUrl;
            key = series ? _seriesSettings.ApiKey : _movieSettings.ApiKey;
            // Do not send secrets to a URL with userinfo, redirect or
            // non-IP hostname. Only the matching configured MV API host.
            return !string.IsNullOrWhiteSpace(key) &&
                   Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                   uri.Scheme is "http" or "https" &&
                   System.Net.IPAddress.TryParse(uri.Host, out _) &&
                   uri.UserInfo.Length == 0 && uri.Query.Length == 0 &&
                   uri.Fragment.Length == 0;
        }

        private static HttpRequest BuildRequest(string url, string key, string resource)
        {
            var request = new HttpRequestBuilder(url.TrimEnd('/'))
                .Resource(resource)
                .SetHeader("X-Series-Vision-Key", key)
                .Build();
            request.AllowAutoRedirect = false;
            request.StoreRequestCookie = false;
            request.StoreResponseCookie = false;
            request.LogResponseContent = false;
            request.RequestTimeout = TimeSpan.FromSeconds(7);
            return request;
        }

        private static string ValidImdb(string imdb)
        {
            return MediaVision.Core.Parser.Parser.NormalizeImdbId(imdb);
        }
    }
}
