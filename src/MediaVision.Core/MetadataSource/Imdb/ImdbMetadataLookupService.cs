using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using MediaVision.Common.Http;
using Newtonsoft.Json;
using NLog;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public class ImdbMetadataLookupService : IImdbMetadataLookup
    {
        private readonly IHttpClient _httpClient;
        private readonly IImdbIndex _localIndex;
        private readonly Func<bool> _isConfigured;
        private readonly Func<string> _baseUrl;
        private readonly Func<string> _apiKey;
        private readonly Logger _logger;

        public ImdbMetadataLookupService(IHttpClient httpClient,
                                         IImdbIndex localIndex,
                                         IImdbMetadataServiceSettings settings,
                                         Logger logger)
            : this(httpClient, localIndex, () => settings.IsConfigured, () => settings.BaseUrl, () => settings.ApiKey, logger)
        {
        }

        protected ImdbMetadataLookupService(IHttpClient httpClient,
                                            IImdbIndex localIndex,
                                            Func<bool> isConfigured,
                                            Func<string> baseUrl,
                                            Func<string> apiKey,
                                            Logger logger)
        {
            _httpClient = httpClient;
            _localIndex = localIndex;
            _isConfigured = isConfigured;
            _baseUrl = baseUrl;
            _apiKey = apiKey;
            _logger = logger;
        }

        public ImdbTitleEntry GetTitle(string imdbId)
        {
            if (!_isConfigured())
            {
                if (!_localIndex.Exists())
                {
                    throw new ImdbMetadataServiceException(
                        "IMDb title lookup unavailable: no configured metadata API and no local index");
                }

                return _localIndex.GetTitle(imdbId);
            }

            try
            {
                var response = Get($"api/v1/titles/{imdbId}");

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                EnsureSuccess(response, imdbId);

                var resource = JsonConvert.DeserializeObject<ImdbTitleResource>(response.Content);
                return resource == null ? null : ToTitleEntry(resource);
            }
            catch (Exception ex) when (ex is not ImdbMetadataServiceException)
            {
                return FallbackTitleOrThrow(imdbId, ex);
            }
            catch (ImdbMetadataServiceException ex)
            {
                return FallbackTitleOrThrow(imdbId, ex);
            }
        }

        public List<ImdbTitleEntry> SearchTitles(
            string term,
            int? year,
            IReadOnlyCollection<string> titleTypes,
            int limit = 20)
        {
            return SearchTitlesCore(term, year, titleTypes, limit, false);
        }

        public List<ImdbTitleEntry> SearchTitlesWithDetails(
            string term,
            int? year,
            IReadOnlyCollection<string> titleTypes,
            int limit = 20)
        {
            return SearchTitlesCore(term, year, titleTypes, limit, true);
        }

        private List<ImdbTitleEntry> SearchTitlesCore(
            string term,
            int? year,
            IReadOnlyCollection<string> titleTypes,
            int limit,
            bool includeDetails)
        {
            // Both managers import folder titles with an optional (YYYY).
            // Normalize it before ANY lookup, so older API versions and the
            // local fallback make the same single indexed title query.
            // An explicit year conflict is rejected, never silently guessed.
            var folderName = term?.Trim() ?? string.Empty;
            var suffix = Regex.Match(folderName,
                @"^(?<name>.+?)\s+\((?<year>(?:18|19|20)\d{2})\)$");
            if (suffix.Success &&
                int.TryParse(suffix.Groups["year"].Value, out var suffixYear))
            {
                if (year.HasValue && year.Value != suffixYear)
                {
                    return new List<ImdbTitleEntry>();
                }

                term = suffix.Groups["name"].Value.Trim();
                year ??= suffixYear;
            }

            if (!_isConfigured())
            {
                // A provider with no configured endpoint/key AND no local IMDb
                // index is unavailable, not a successful empty search.
                // Normal Series/Movie lookups may use only their own enabled
                // provider fallback; import identity checks still fail closed.
                if (!_localIndex.Exists())
                {
                    throw new ImdbMetadataServiceException(
                        "IMDb title lookup unavailable: no configured metadata API and no local index");
                }

                return SearchWithAlternatives(
                    term,
                    year,
                    limit,
                    query => _localIndex.SearchTitles(query, year, titleTypes, limit),
                    includeDetails);
            }

            var remoteRequests = 0;
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var result = SearchWithAlternatives(
                    term,
                    year,
                    limit,
                    query =>
                    {
                        remoteRequests++;
                        return SearchRemoteTitles(query, year, titleTypes, limit, includeDetails);
                    },
                    includeDetails);
                _logger.Debug(
                    "IMDb API title search: {0} HTTP request(s), {1} result(s), details={2}, elapsed={3}ms",
                    remoteRequests,
                    result.Count,
                    includeDetails,
                    elapsed.ElapsedMilliseconds);
                return result;
            }
            catch (Exception ex)
            {
                // A partially populated local IMDb index cannot establish
                // that a failed remote import search has no competing IDs.
                // Preserve ordinary lookup fallback, but never silently
                // convert missing import identity evidence into a match.
                if (includeDetails)
                {
                    throw new ImdbMetadataServiceException(
                        $"Unable to verify complete IMDb import title candidates for {term}",
                        ex);
                }

                if (_localIndex.Exists())
                {
                    _logger.Warn(ex, "Media Vision metadata service title search failed for {0}; using local IMDb index fallback", term);
                    return SearchWithAlternatives(
                        term,
                        year,
                        limit,
                        query => _localIndex.SearchTitles(query, year, titleTypes, limit),
                        includeDetails);
                }

                throw new ImdbMetadataServiceException($"Unable to search IMDb title metadata for {term}", ex);
            }
        }

        private List<ImdbTitleEntry> SearchRemoteTitles(
            string term,
            int? year,
            IReadOnlyCollection<string> titleTypes,
            int limit,
            bool includeDetails)
        {
            var types = titleTypes == null ? string.Empty : string.Join(",", titleTypes);
            var resource = $"api/v1/search/titles?term={Uri.EscapeDataString(term ?? string.Empty)}" +
                           $"&types={Uri.EscapeDataString(types)}&limit={limit}";

            if (year.HasValue)
            {
                resource += $"&year={year.Value}";
            }

            // Movies preserve their existing enrichment, while Series only
            // requests local-index details from the explicit Import flow.
            if (includeDetails || (titleTypes != null && titleTypes.Contains("movie")))
            {
                resource += "&details=true";
            }

            var response = Get(resource);
            EnsureSuccess(response, term);

            var resources = JsonConvert.DeserializeObject<List<ImdbTitleResource>>(response.Content) ??
                            new List<ImdbTitleResource>();

            return resources.Select(ToTitleEntry).ToList();
        }

        // The IMDb service indexes exact and beginning-of-title spelling. Media
        // folder names frequently omit punctuation or the article "The", e.g.
        // "2001 A Space Odyssey" vs "2001: A Space Odyssey". Retry only bounded,
        // deterministic title variants when no year-compatible canonical match
        // exists. Both managers use this *implementation* but retain their own
        // credentials, metadata ownership and lookup configuration.
        private static List<ImdbTitleEntry> SearchWithAlternatives(
            string term,
            int? year,
            int limit,
            Func<string, List<ImdbTitleEntry>> search,
            bool verifyEquivalentImportTitles = false)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return search(term) ?? new List<ImdbTitleEntry>();
            }

            if (Regex.IsMatch(term.Trim(), @"^tt\d{7,}$", RegexOptions.IgnoreCase))
            {
                var identity = ImdbTsvReader.ParseTconst(term.Trim().ToLowerInvariant());
                return (search(term.Trim().ToLowerInvariant()) ?? new List<ImdbTitleEntry>())
                    .Where(candidate => candidate != null && candidate.Tconst == identity &&
                                        (!year.HasValue || candidate.StartYear == year.Value))
                    .ToList();
            }

            // Normalize every requested Series/Movie search term BEFORE its
            // first lookup. Preserve the original title for canonical ID/year
            // comparison and retry its exact spelling only if needed.
            var primaryQuery = TitleSearchNormalizer.NormalizeQuery(term);
            var results = search(primaryQuery) ?? new List<ImdbTitleEntry>();
            var alreadyHasExactMatch = HasCanonicalMatch(results, term, year);
            if (alreadyHasExactMatch && !verifyEquivalentImportTitles)
            {
                return results;
            }

            var combined = new List<ImdbTitleEntry>(results);
            var seen = new HashSet<long>(results.Where(title => title != null).Select(title => title.Tconst));
            var issued = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { primaryQuery };

            // An exact-looking result under one spelling does not rule out a
            // different IMDb identity under an equivalent article/punctuation
            // spelling. Import-only lookups check at most five bounded
            // variants, including "The", "A" and "An" spellings after an
            // exact primary match. Ordinary title lookup retains its
            // original single-request fast path.
            const int extraQueryBudget = 5;
            foreach (var alternative in new[] { term }
                         .Concat(GetSearchAlternatives(term))
                         .Where(issued.Add)
                         .Take(extraQueryBudget))
            {
                List<ImdbTitleEntry> candidates;
                try
                {
                    candidates = search(alternative) ?? new List<ImdbTitleEntry>();
                }
                catch (Exception) when (!verifyEquivalentImportTitles)
                {
                    // Ordinary title lookup preserves its best-effort
                    // retry behavior. Import identity selection is different:
                    // an unavailable variant means the rival set is unknown,
                    // so that failure must reach the caller rather than
                    // misrepresent a partial page as complete.
                    break;
                }

                foreach (var candidate in candidates)
                {
                    if (candidate != null && candidate.Tconst > 0 && seen.Add(candidate.Tconst))
                    {
                        combined.Add(candidate);
                    }
                }

                if (!verifyEquivalentImportTitles &&
                    HasCanonicalMatch(combined, term, year))
                {
                    break;
                }
            }

            if (combined.Count == results.Count)
            {
                return results;
            }

            var canonical = CanonicalTitle(term);
            var ranked = combined
                .OrderByDescending(title => title != null && year.HasValue && title.StartYear == year.Value)
                .ThenByDescending(title => title != null &&
                    (CanonicalTitle(title.PrimaryTitle) == canonical ||
                     CanonicalTitle(title.OriginalTitle) == canonical));

            // Import pages must retain every distinct identity discovered by
            // the bounded alternative-title requests. Truncating the union to
            // a single request's page limit can hide an IMDb rival and allow
            // the UI to treat a partial candidate set as unambiguous.
            // Ordinary searches keep their established result limit.
            return verifyEquivalentImportTitles
                ? ranked.ToList()
                : ranked.Take(Math.Clamp(limit, 1, 100)).ToList();
        }

        private static bool HasCanonicalMatch(IEnumerable<ImdbTitleEntry> results, string term, int? year)
        {
            // SearchTitlesCore normalizes a trailing folder year once,
            // before either remote or local fallback queries reach here.
            var canonical = CanonicalTitle(term);
            return canonical.Length > 0 && results.Any(title =>
                title != null &&
                (!year.HasValue || title.StartYear == year.Value) &&
                (CanonicalTitle(title.PrimaryTitle) == canonical ||
                 CanonicalTitle(title.OriginalTitle) == canonical));
        }

        private static IEnumerable<string> GetSearchAlternatives(string term)
        {
            term = term.Trim();
            var emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { term };
            var variants = new List<string>();

            void Add(string value)
            {
                if (!string.IsNullOrWhiteSpace(value) && emitted.Add(value))
                {
                    variants.Add(value);
                }
            }

            var leadingArticle = Regex.Match(
                term,
                @"^(?:The|An|A)\s+(?<title>.+)$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (leadingArticle.Success)
            {
                Add(leadingArticle.Groups["title"].Value.TrimStart());
            }
            else if (term.Length > 3)
            {
                // These may be distinct official IMDb productions. The
                // import UI must see the competing IDs to withhold an
                // automatic choice; no article variant is proof of identity.
                Add("The " + term);
                Add("An " + term);
                Add("A " + term);
            }

            // IMDb punctuation is significant for its indexed title search,
            // even when folder matching intentionally ignores it.
            var numericSeparator = Regex.Match(term, @"^(\d{2,4})\s+(\p{L}.+)$");
            if (numericSeparator.Success)
            {
                Add(numericSeparator.Groups[1].Value + ": " + numericSeparator.Groups[2].Value);
            }

            if (Regex.IsMatch(term, @"\band\b", RegexOptions.IgnoreCase))
            {
                Add(Regex.Replace(term, @"\band\b", "&", RegexOptions.IgnoreCase));
            }

            if (term.Contains('&'))
            {
                Add(term.Replace("&", "and"));
            }

            // All punctuation, spacing and accents are normalized uniformly
            // by the shared query normalizer rather than per-title exceptions.
            Add(TitleSearchNormalizer.NormalizeQuery(term));

            return variants;
        }

        private static string CanonicalTitle(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            if (value.StartsWith("The ", StringComparison.OrdinalIgnoreCase))
            {
                value = value[4..];
            }

            var normalized = value.Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder(normalized.Length);
            foreach (var c in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                if (c == '&')
                {
                    builder.Append("and");
                }
                else if (char.IsLetterOrDigit(c))
                {
                    builder.Append(char.ToLowerInvariant(c));
                }
            }

            return builder.ToString();
        }

        public SeriesImdbIdentityCohort GetSeriesIdentityCohort(string term)
        {
            if (!_isConfigured())
            {
                return null;
            }

            try
            {
                var response = Get($"api/v1/search/series-identities?term={Uri.EscapeDataString(term)}");

                // Compatibility with previous independent API versions.
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                EnsureSuccess(response, term);
                var cohort = JsonConvert.DeserializeObject<SeriesIdentityCohortResource>(response.Content);
                if (cohort == null || !cohort.Complete || cohort.Candidates == null ||
                    cohort.IndexedSeries <= 0 || cohort.IndexedAliases < 0 ||
                    cohort.Candidates.Count > 100 ||
                    cohort.Candidates.Any(row => row == null ||
                        Parser.Parser.NormalizeImdbId(row.ImdbId) == null ||
                        row.TitleType is not ("tvSeries" or "tvMiniSeries")))
                {
                    return new SeriesImdbIdentityCohort { Complete = false, Reason = cohort?.Reason ?? "incomplete_candidate_page" };
                }

                return new SeriesImdbIdentityCohort
                {
                    Complete = true,
                    Candidates = cohort.Candidates.Select(ToTitleEntry).ToList(),
                    IndexedSeries = cohort.IndexedSeries,
                    IndexedAliases = cohort.IndexedAliases,
                    GenerationId = cohort.GenerationId
                };
            }
            catch (Exception ex)
            {
                throw new ImdbMetadataServiceException("Unable to verify complete Series identity cohort", ex);
            }
        }

        public MovieImdbIdentityCohort GetMovieIdentityCohort(string term)
        {
            if (!_isConfigured())
            {
                return null;
            }

            try
            {
                var response = Get($"api/v1/search/movie-identities?term={Uri.EscapeDataString(term)}", TimeSpan.FromMinutes(4));

                // Compatibility with previous independent API versions.
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                EnsureSuccess(response, term);
                var cohort = JsonConvert.DeserializeObject<MovieIdentityCohortResource>(response.Content);
                if (cohort == null || !cohort.Complete || cohort.Candidates == null ||
                    string.IsNullOrWhiteSpace(cohort.GenerationId) || cohort.IndexedMovies <= 0 || cohort.IndexedAliases < 0 ||
                    cohort.Candidates.Count > 512 ||
                    cohort.Candidates.Any(row => row == null ||
                        Parser.Parser.NormalizeImdbId(row.ImdbId) == null ||
                        row.TitleType is not ("movie" or "tvMovie" or "video" or "short" or "tvShort" or "tvSpecial")))
                {
                    return new MovieImdbIdentityCohort { Complete = false, Reason = cohort?.Reason ?? "incomplete_candidate_page" };
                }

                return new MovieImdbIdentityCohort
                {
                    Complete = true,
                    Candidates = cohort.Candidates.Select(ToTitleEntry).ToList(),
                    IndexedMovies = cohort.IndexedMovies,
                    IndexedAliases = cohort.IndexedAliases,
                    GenerationId = cohort.GenerationId
                };
            }
            catch (Exception ex)
            {
                throw new ImdbMetadataServiceException("Unable to verify complete Movie identity cohort", ex);
            }
        }

        private sealed class MovieIdentityCohortResource
        {
            public bool Complete { get; set; }
            public List<ImdbTitleResource> Candidates { get; set; }
            public long IndexedMovies { get; set; }
            public long IndexedAliases { get; set; }
            public string GenerationId { get; set; }
            public string Reason { get; set; }
        }

        private sealed class SeriesIdentityCohortResource
        {
            public bool Complete { get; set; }
            public List<ImdbTitleResource> Candidates { get; set; }
            public long IndexedSeries { get; set; }
            public long IndexedAliases { get; set; }
            public string GenerationId { get; set; }
            public string Reason { get; set; }
        }

        public List<ImdbEpisodeEntry> GetImportEpisodes(string imdbId)
        {
            if (!_isConfigured())
            {
                return null;
            }

            try
            {
                var response = Get($"api/v1/series/{imdbId}/episodes");
                EnsureSuccess(response, imdbId);
                var rows = JsonConvert.DeserializeObject<List<ImdbEpisodeResource>>(response.Content);
                return rows?.Select(ToEpisodeEntry).ToList();
            }
            catch (Exception ex)
            {
                throw new ImdbMetadataServiceException("Unable to verify official IMDb episode inventory", ex);
            }
        }

        public List<ImdbAlternateTitleEntry> GetImportAlternateTitles(string imdbId)
        {
            if (!_isConfigured())
            {
                return null;
            }

            try
            {
                var response = Get($"api/v1/titles/{imdbId}/akas");
                EnsureSuccess(response, imdbId);
                var rows = JsonConvert.DeserializeObject<List<ImdbAlternateTitleResource>>(response.Content);
                return rows?.Where(row => !string.IsNullOrWhiteSpace(row.Title))
                    .Select(ToAlternateTitleEntry).ToList();
            }
            catch (Exception ex)
            {
                throw new ImdbMetadataServiceException("Unable to verify official IMDb alternate titles", ex);
            }
        }

        public List<ImdbAlternateTitleEntry> GetAlternateTitles(string imdbId)
        {
            if (!_isConfigured())
            {
                return new List<ImdbAlternateTitleEntry>();
            }

            try
            {
                var response = Get($"api/v1/titles/{imdbId}/akas");
                EnsureSuccess(response, imdbId);

                var resources =
                    JsonConvert.DeserializeObject<List<ImdbAlternateTitleResource>>(
                        response.Content) ??
                    new List<ImdbAlternateTitleResource>();

                return resources
                    .Where(resource => !string.IsNullOrWhiteSpace(resource.Title))
                    .Select(ToAlternateTitleEntry)
                    .ToList();
            }
            catch (Exception ex)
            {
                _logger.Warn(
                    ex,
                    "Optional IMDb alternate-title lookup failed for {0}; translated Movie naming will fall back to the primary title",
                    imdbId);
                return new List<ImdbAlternateTitleEntry>();
            }
        }

        public ImdbRatingEntry GetRating(string imdbId)
        {
            if (!_isConfigured())
            {
                return null;
            }

            try
            {
                var response = Get($"api/v1/titles/{imdbId}/rating");

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                EnsureSuccess(response, imdbId);

                var rating = JsonConvert.DeserializeObject<ImdbRatingEntry>(response.Content);

                return rating != null &&
                       double.IsFinite(rating.AverageRating) &&
                       rating.AverageRating >= 1 &&
                       rating.AverageRating <= 10 &&
                       rating.NumVotes > 0
                    ? rating
                    : null;
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Optional IMDb rating lookup failed for {0}", imdbId);
                return null;
            }
        }

        public ImdbCrewEntry GetCrew(string imdbId)
        {
            if (!_isConfigured())
            {
                return null;
            }

            try
            {
                var response = Get($"api/v1/titles/{imdbId}/crew");

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return new ImdbCrewEntry
                    {
                        ImdbId = imdbId
                    };
                }

                EnsureSuccess(response, imdbId);

                var resource =
                    JsonConvert.DeserializeObject<ImdbCrewResource>(
                        response.Content);

                return resource == null
                    ? new ImdbCrewEntry
                    {
                        ImdbId = imdbId
                    }
                    : new ImdbCrewEntry
                    {
                        ImdbId = resource.ImdbId,
                        DirectorIds =
                            resource.DirectorIds ??
                            new List<string>(),
                        WriterIds =
                            resource.WriterIds ??
                            new List<string>()
                    };
            }
            catch (Exception ex)
            {
                _logger.Warn(
                    ex,
                    "Optional IMDb crew lookup failed for {0}",
                    imdbId);
                return null;
            }
        }

        public List<ImdbPrincipalEntry> GetPrincipals(
            string imdbId)
        {
            if (!_isConfigured())
            {
                return null;
            }

            try
            {
                var response = Get(
                    $"api/v1/titles/{imdbId}/principals");
                EnsureSuccess(response, imdbId);

                var resources =
                    JsonConvert.DeserializeObject<
                        List<ImdbPrincipalResource>>(
                            response.Content) ??
                    new List<ImdbPrincipalResource>();

                return resources
                    .Where(resource =>
                        !string.IsNullOrWhiteSpace(
                            resource.NameId))
                    .Select(resource =>
                        new ImdbPrincipalEntry
                        {
                            ImdbId = resource.ImdbId,
                            Ordering = resource.Ordering,
                            NameId = resource.NameId,
                            Category = resource.Category,
                            Job = resource.Job,
                            Characters = resource.Characters,
                            PrimaryName = resource.PrimaryName
                        })
                    .ToList();
            }
            catch (Exception ex)
            {
                _logger.Warn(
                    ex,
                    "Optional IMDb principals lookup failed for {0}",
                    imdbId);
                return null;
            }
        }

        public ImdbNameEntry GetName(string nameId)
        {
            if (!_isConfigured() ||
                string.IsNullOrWhiteSpace(nameId))
            {
                return null;
            }

            try
            {
                var response = Get(
                    $"api/v1/names/{nameId}");

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                EnsureSuccess(response, nameId);

                var resource =
                    JsonConvert.DeserializeObject<ImdbNameResource>(
                        response.Content);

                return resource == null
                    ? null
                    : new ImdbNameEntry
                    {
                        NameId = resource.NameId,
                        PrimaryName = resource.PrimaryName
                    };
            }
            catch (Exception ex)
            {
                _logger.Warn(
                    ex,
                    "Optional IMDb name lookup failed for {0}",
                    nameId);
                return null;
            }
        }

        public ImdbTitleEntry GetSeries(string imdbId)
        {
            if (!_isConfigured())
            {
                if (!_localIndex.Exists())
                {
                    throw new ImdbMetadataServiceException(
                        "IMDb series lookup unavailable: no configured metadata API and no local index");
                }

                return _localIndex.GetSeries(imdbId);
            }

            try
            {
                var response = Get($"api/v1/series/{imdbId}");

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                EnsureSuccess(response, imdbId);

                var resource = JsonConvert.DeserializeObject<ImdbTitleResource>(response.Content);
                return resource == null ? null : ToTitleEntry(resource);
            }
            catch (Exception ex) when (ex is not ImdbMetadataServiceException)
            {
                return FallbackSeriesOrThrow(imdbId, ex);
            }
            catch (ImdbMetadataServiceException ex)
            {
                return FallbackSeriesOrThrow(imdbId, ex);
            }
        }

        public List<ImdbEpisodeEntry> GetEpisodes(string imdbId)
        {
            if (!_isConfigured())
            {
                if (!_localIndex.Exists())
                {
                    throw new ImdbMetadataServiceException(
                        "IMDb episode lookup unavailable: no configured metadata API and no local index");
                }

                return _localIndex.GetEpisodes(imdbId);
            }

            try
            {
                var response = Get($"api/v1/series/{imdbId}/episodes");
                EnsureSuccess(response, imdbId);

                var resources = JsonConvert.DeserializeObject<List<ImdbEpisodeResource>>(response.Content) ?? new List<ImdbEpisodeResource>();
                var result = new List<ImdbEpisodeEntry>(resources.Count);

                foreach (var resource in resources)
                {
                    result.Add(ToEpisodeEntry(resource));
                }

                return result;
            }
            catch (Exception ex) when (ex is not ImdbMetadataServiceException)
            {
                return FallbackEpisodesOrThrow(imdbId, ex);
            }
            catch (ImdbMetadataServiceException ex)
            {
                return FallbackEpisodesOrThrow(imdbId, ex);
            }
        }

        private HttpResponse Get(string resource, TimeSpan? timeout = null)
        {
            var builder = new HttpRequestBuilder(_baseUrl())
                .Resource(resource)
                .Accept(HttpAccept.Json)
                .SetHeader("X-Series-Vision-Key", _apiKey());

            builder.SuppressHttpError = true;
            builder.LogResponseContent = false;

            var request = builder.Build();
            if (timeout.HasValue)
            {
                request.RequestTimeout = timeout.Value;
            }

            return _httpClient.Get(request);
        }

        private static void EnsureSuccess(HttpResponse response, string imdbId)
        {
            if ((int)response.StatusCode < 300)
            {
                return;
            }

            throw new ImdbMetadataServiceException($"Media Vision metadata service returned HTTP {(int)response.StatusCode} for {imdbId}");
        }

        private ImdbTitleEntry FallbackTitleOrThrow(string imdbId, Exception exception)
        {
            if (_localIndex.Exists())
            {
                _logger.Warn(exception, "Media Vision metadata service failed for {0}; using the local IMDb title index fallback", imdbId);
                return _localIndex.GetTitle(imdbId);
            }

            throw new ImdbMetadataServiceException($"Unable to retrieve IMDb title metadata for {imdbId}", exception);
        }

        private ImdbTitleEntry FallbackSeriesOrThrow(string imdbId, Exception exception)
        {
            if (_localIndex.Exists())
            {
                _logger.Warn(exception, "Series Vision metadata service failed for {0}; using the local IMDb index fallback", imdbId);
                return _localIndex.GetSeries(imdbId);
            }

            throw new ImdbMetadataServiceException($"Unable to retrieve IMDb series metadata for {imdbId}", exception);
        }

        private List<ImdbEpisodeEntry> FallbackEpisodesOrThrow(string imdbId, Exception exception)
        {
            if (_localIndex.Exists())
            {
                _logger.Warn(exception, "Series Vision metadata service failed for {0}; using the local IMDb episode index fallback", imdbId);
                return _localIndex.GetEpisodes(imdbId);
            }

            throw new ImdbMetadataServiceException($"Unable to retrieve IMDb episode metadata for {imdbId}", exception);
        }

        private static ImdbTitleEntry ToTitleEntry(ImdbTitleResource resource)
        {
            return new ImdbTitleEntry
            {
                Tconst = ImdbTsvReader.ParseTconst(resource.ImdbId),
                TitleType = resource.TitleType,
                PrimaryTitle = resource.PrimaryTitle,
                OriginalTitle = resource.OriginalTitle,
                StartYear = resource.StartYear ?? 0,
                EndYear = resource.EndYear ?? 0,
                RuntimeMinutes = resource.RuntimeMinutes ?? 0,
                Genres = resource.Genres ?? new List<string>(),
                Rating = resource.Rating,
                Actors = resource.Actors ?? new List<string>()
            };
        }

        private static ImdbAlternateTitleEntry ToAlternateTitleEntry(
            ImdbAlternateTitleResource resource)
        {
            return new ImdbAlternateTitleEntry
            {
                Ordering = resource.Ordering,
                Title = resource.Title,
                Region = resource.Region,
                Language = resource.Language,
                Types = resource.Types,
                Attributes = resource.Attributes,
                IsOriginalTitle = resource.IsOriginalTitle
            };
        }

        private static ImdbEpisodeEntry ToEpisodeEntry(ImdbEpisodeResource resource)
        {
            return new ImdbEpisodeEntry
            {
                Tconst = ImdbTsvReader.ParseTconst(resource.ImdbId),
                ParentTconst = ImdbTsvReader.ParseTconst(resource.ParentImdbId),
                SeasonNumber = resource.SeasonNumber ?? 0,
                EpisodeNumber = resource.EpisodeNumber ?? 0,
                PrimaryTitle = resource.Title,
                OriginalTitle = resource.Title,
                RuntimeMinutes = resource.RuntimeMinutes ?? 0
            };
        }

        private sealed class ImdbTitleResource
        {
            public string ImdbId { get; set; }
            public string TitleType { get; set; }
            public string PrimaryTitle { get; set; }
            public string OriginalTitle { get; set; }
            public int? StartYear { get; set; }
            public int? EndYear { get; set; }
            public int? RuntimeMinutes { get; set; }
            public List<string> Genres { get; set; }
            public double? Rating { get; set; }
            public List<string> Actors { get; set; }
        }

        private sealed class ImdbAlternateTitleResource
        {
            public int Ordering { get; set; }
            public string Title { get; set; }
            public string Region { get; set; }
            public string Language { get; set; }
            public string Types { get; set; }
            public string Attributes { get; set; }
            public bool? IsOriginalTitle { get; set; }
        }

        private sealed class ImdbCrewResource
        {
            public string ImdbId { get; set; }
            public List<string> DirectorIds { get; set; }
            public List<string> WriterIds { get; set; }
        }

        private sealed class ImdbPrincipalResource
        {
            public string ImdbId { get; set; }
            public int Ordering { get; set; }
            public string NameId { get; set; }
            public string Category { get; set; }
            public string Job { get; set; }
            public string Characters { get; set; }
            public string PrimaryName { get; set; }
        }

        private sealed class ImdbNameResource
        {
            public string NameId { get; set; }
            public string PrimaryName { get; set; }
        }

        private sealed class ImdbEpisodeResource
        {
            public string ImdbId { get; set; }
            public string ParentImdbId { get; set; }
            public int? SeasonNumber { get; set; }
            public int? EpisodeNumber { get; set; }
            public string Title { get; set; }
            public int? RuntimeMinutes { get; set; }
        }
    }
}
