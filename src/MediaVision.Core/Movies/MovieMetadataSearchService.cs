using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.MetadataSource.Tmdb;
using MediaVision.Core.Parser;
using NLog;

namespace MediaVision.Core.Movies
{
    public interface IMovieMetadataSearchService
    {
        List<Movie> Search(string term, int? year = null, int limit = 20);

        MovieImportMatchDecision DecideImport(string term, int? year = null, bool includeShortFilms = true, CancellationToken cancellationToken = default) => new MovieImportMatchDecision { Reason = "independent_identity_unverified" };

        MovieImportDiscoveryResult DiscoverImport(string term, int? year = null, CancellationToken cancellationToken = default) =>
            new MovieImportDiscoveryResult { Status = "unavailable" };

        // An independent Movies-only importer can request bounded title
        // variant rival coverage without changing ordinary search behavior.
        List<Movie> SearchForImport(string term, int? year = null, int limit = 20) =>
            Search(term, year, limit);

        // Verification-only distinct Movie provider evidence. Never replaces configured Movies
        // lookup ownership or initiates an import.
        List<Movie> SearchIndependent(string term, int? year = null, int limit = 20) =>
            new List<Movie>();
    }

    // Lookup-only metadata: does not add fields to the persisted Movie model.
    public class MovieSearchCandidate : Movie
    {
        public List<string> PreviewActors { get; set; } = new List<string>();
        public MovieMetadataSource LookupSource { get; set; }
        public int? LookupVerifiedTmdbYear { get; set; }
        public int? LookupVerifiedTmdbId { get; set; }
        public DateTime? LookupPremiere { get; set; }
    }

    public class MovieMetadataSearchService : IMovieMetadataSearchService
    {
        private static readonly string[] MovieTitleTypes =
        {
            "movie",
            "tvMovie",
            "video",
            "short",
            "tvShort",
            "tvSpecial"
        };

        private static readonly SemaphoreSlim DiscoveryGate = new(1, 1);
        private static DateTime _discoveryNextRequest = DateTime.MinValue;

        private readonly IMovieImdbMetadataLookup _imdbLookup;
        private readonly ITmdbMovieMetadataLookup _tmdbLookup;
        private readonly Logger _logger;
        private readonly IMovieMetadataPreferencesService _preferences;

        public MovieMetadataSearchService(
            IMovieImdbMetadataLookup imdbLookup,
            ITmdbMovieMetadataLookup tmdbLookup,
            IMovieMetadataPreferencesService preferences,
            Logger logger)
        {
            _imdbLookup = imdbLookup;
            _tmdbLookup = tmdbLookup;
            _logger = logger;
            _preferences = preferences;
        }

        public MovieImportMatchDecision DecideImport(string term, int? year = null, bool includeShortFilms = true, CancellationToken cancellationToken = default)
        {
            var preferences = _preferences.Get() ?? new MovieMetadataPreferences();
            var lookupTerm = DecodeTitleAmpersand(term);
            var decision = MovieImportDecisionEngine.Decide(lookupTerm, year, preferences, _imdbLookup, _tmdbLookup, () => SearchForImport(lookupTerm, year), includeShortFilms, cancellationToken);

            // The complete evidence is retained; presentation prefers this
            // manager's configured provider, not the other manager's state.
            decision.Candidates = decision.Candidates.OrderByDescending(row => row.MetadataSource == preferences.PrimarySource).ToList();
            return decision;
        }

        public MovieImportDiscoveryResult DiscoverImport(string term, int? year = null, CancellationToken cancellationToken = default)
        {
            var preferences = _preferences.Get() ?? new MovieMetadataPreferences();
            if (!preferences.TmdbEnabled || preferences.PrimarySource != MovieMetadataSource.Tmdb)
            {
                return new MovieImportDiscoveryResult { Status = "unavailable" };
            }

            if (!DiscoveryGate.Wait(0, cancellationToken))
            {
                return new MovieImportDiscoveryResult { Status = "busy" };
            }

            try
            {
                if (_discoveryNextRequest > DateTime.UtcNow.AddSeconds(3))
                {
                    return new MovieImportDiscoveryResult { Status = "cooldown" };
                }

                var firstRequest = true;
                void Pace()
                {
                    var delay = firstRequest ? _discoveryNextRequest - DateTime.UtcNow : TimeSpan.FromSeconds(2.5);
                    firstRequest = false;
                    if (delay > TimeSpan.Zero)
                    {
                        cancellationToken.WaitHandle.WaitOne(delay);
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    _discoveryNextRequest = DateTime.UtcNow.AddSeconds(2.5);
                }

                // Explicit discovery has one worker and no waiting queue.
                // Space requests, and back off after incomplete provider evidence.
                var result = MovieImportDiscovery.Execute(term, year, _tmdbLookup, Pace, cancellationToken);
                _discoveryNextRequest = DateTime.UtcNow.AddSeconds(result.Status == "partial" ? 30 : 2.5);
                return result;
            }
            finally
            {
                DiscoveryGate.Release();
            }
        }

        public List<Movie> SearchIndependent(string term, int? year = null, int limit = 20)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return new List<Movie>();
            }

            var preferences = _preferences.Get() ?? new MovieMetadataPreferences();
            if (preferences.PrimarySource == MovieMetadataSource.Tmdb)
            {
                return preferences.ImdbEnabled
                    ? MapImdbImportTitles(
                        term.Trim(),
                        year,
                        _imdbLookup.SearchTitlesWithDetails(term.Trim(), year, MovieTitleTypes, limit),
                        preferences.TmdbEnabled)
                    : new List<Movie>();
            }

            if (!preferences.TmdbEnabled)
            {
                return new List<Movie>();
            }

            // Independent evidence is read-only; never consult Series.
            return CheckedImportCandidates(_tmdbLookup.SearchImportCandidates(term.Trim(), year, limit))
                .Where(movie => movie.TmdbId > 0)
                .Select(MapTmdbIndependentVerification)
                .Cast<Movie>()
                .ToList();
        }

        public List<Movie> Search(string term, int? year = null, int limit = 20) =>
            SearchInternal(term, year, limit, false);

        public List<Movie> SearchForImport(string term, int? year = null, int limit = 20) =>
            SearchInternal(term, year, limit, true);

        private List<Movie> SearchInternal(string term, int? year, int limit, bool importMode)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return new List<Movie>();
            }

            var trimmedTerm = term.Trim();

            // An explicitly contradictory folder year is a definitive miss,
            // not an IMDb outage. Do not fall through to a slow remote TMDB
            // request that could return the wrong remake or a network error.
            var folderYearMatch = System.Text.RegularExpressions.Regex.Match(
                trimmedTerm,
                @"^.+\s+\((?<year>(?:18|19|20)\d{2})\)$");
            if (year.HasValue &&
                folderYearMatch.Success &&
                int.TryParse(folderYearMatch.Groups["year"].Value, out var folderYear) &&
                folderYear != year.Value)
            {
                return new List<Movie>();
            }

            // Only the Movie manager's settings choose provider precedence.
            // Empty results may try the enabled secondary source as before.
            var preferences = _preferences.Get() ?? new MovieMetadataPreferences();
            var order = preferences.GetLookupOrder();
            for (var index = 0; index < order.Count; index++)
            {
                var source = order[index];
                var hasFallback = index + 1 < order.Count;
                try
                {
                    List<Movie> candidates;
                    if (source == MovieMetadataSource.Imdb)
                    {
                        var imdbTitles = importMode
                            ? _imdbLookup.SearchTitlesWithDetails(trimmedTerm, year, MovieTitleTypes, limit)
                            : _imdbLookup.SearchTitles(trimmedTerm, year, MovieTitleTypes, limit);

                        candidates = importMode
                            ? MapImdbImportTitles(trimmedTerm, year, imdbTitles, preferences.TmdbEnabled)
                            : imdbTitles.Select(MapImdbTitle).Cast<Movie>().ToList();
                    }
                    else
                    {
                        candidates = (importMode
                                ? CheckedImportCandidates(_tmdbLookup.SearchImportCandidates(trimmedTerm, year, limit))
                                : _tmdbLookup.Search(trimmedTerm, year, limit))
                            .Where(movie => movie.TmdbId > 0)
                            .Select(MapTmdbTitle)
                            .Cast<Movie>()
                            .ToList();
                    }

                    if (candidates.Count > 0 || !hasFallback)
                    {
                        return candidates;
                    }
                }
                catch (ImdbMetadataServiceException ex) when (
                    source == MovieMetadataSource.Imdb &&
                    hasFallback &&
                    !importMode)
                {
                    _logger.Warn(ex, "Private IMDb Movie title lookup unavailable; attempting enabled TMDB fallback");
                }
                catch (TmdbMetadataServiceException) when (
                    source == MovieMetadataSource.Tmdb &&
                    hasFallback &&
                    !importMode)
                {
                    _logger.Debug("Movie TMDB title service unavailable; attempting enabled IMDb fallback");
                }
            }

            return new List<Movie>();
        }

        private static List<Movie> CheckedImportCandidates(List<Movie> rows)
        {
            if (rows == null || rows.Any(row => row == null || row.TmdbId <= 0))
            {
                throw new TmdbMetadataServiceException("Incomplete TMDb Movie import response");
            }

            return rows;
        }

        // Decode only the named ampersand entity, once. Preserve actual provider
        // metadata and all other title words; this is lookup normalization only.
        internal static string DecodeTitleAmpersand(string value) =>
            value?.Replace("&amp;", "&", StringComparison.OrdinalIgnoreCase);

        internal static string ExactTitleKey(string value)
        {
            var builder = new StringBuilder();
            foreach (var c in (DecodeTitleAmpersand(value) ?? string.Empty).Normalize(NormalizationForm.FormD))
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

        private static string RivalTitleKey(string value) => ExactTitleKey(value);

        internal static IEnumerable<string> Names(Movie movie) =>
            new[] { movie.Title, movie.OriginalTitle }.Concat(
                (movie.AlternateTitles ?? new List<MovieAlternateTitle>()).Select(a => a.Title))
                .Where(name => !string.IsNullOrWhiteSpace(name));

        private static bool KnownYear(int year) => year >= 1800 && year <= DateTime.UtcNow.Year + 2;

        private List<Movie> MapImdbImportTitles(string term, int? year, List<ImdbTitleEntry> titles, bool tmdbEnabled)
        {
            var mapped = (titles ?? new List<ImdbTitleEntry>())
                .Where(title => title != null && title.Tconst > 0)
                .Select(title => (MovieSearchCandidate)MapImdbTitle(title)).ToList();
            var exactKey = ExactTitleKey(term);
            var rivalKey = RivalTitleKey(term);
            if (exactKey.Length == 0)
            {
                return mapped.Cast<Movie>().ToList();
            }

            // Search records omit AKAs. Recover actual official aliases on a
            // bounded set of date-compatible results, never infer spelling.
            const int aliasBudget = 12;
            foreach (var candidate in mapped.Where(movie =>
                         (!year.HasValue || movie.Year == year.Value || !KnownYear(movie.Year)) &&
                         !Names(movie).Any(name => ExactTitleKey(name) == exactKey)).Take(aliasBudget))
            {
                var aliases = _imdbLookup.GetImportAlternateTitles(candidate.ImdbId);
                if (aliases != null)
                {
                    candidate.AlternateTitles = aliases
                        .Where(alias => !string.IsNullOrWhiteSpace(alias.Title))
                        .Select(alias => new MovieAlternateTitle { Title = alias.Title, Ordering = alias.Ordering })
                        .ToList();
                }
            }

            // Do not exhaust an external provider on a highly ambiguous
            // query. An absent link, failure, ambiguous crosswalk or unknown
            // date is NOT proof that an undated rival can be excluded.
            if (tmdbEnabled && year.HasValue && KnownYear(year.Value) && rivalKey.Length > 0)
            {
                const int dateProofBudget = 6;
                foreach (var candidate in mapped.Where(movie =>
                             !KnownYear(movie.Year) &&
                             Names(movie).Any(name => RivalTitleKey(name) == rivalKey)).Take(dateProofBudget))
                {
                    try
                    {
                        var proof = _tmdbLookup.GetUniqueImportIdentityByImdbId(candidate.ImdbId);
                        if (proof != null && proof.TmdbId > 0 && KnownYear(proof.Year) &&
                            Parser.Parser.NormalizeImdbId(proof.ImdbId) == candidate.ImdbId &&
                            Names(proof).Select(ExactTitleKey).Intersect(
                                Names(candidate).Select(ExactTitleKey), StringComparer.Ordinal).Any())
                        {
                            candidate.LookupVerifiedTmdbId = proof.TmdbId;
                            candidate.LookupVerifiedTmdbYear = proof.Year;
                        }
                    }
                    catch (TmdbMetadataServiceException)
                    {
                        // Optional positive date evidence unavailable; keep
                        // the original unknown-year identity as a live rival.
                    }
                }
            }

            return mapped.Cast<Movie>().ToList();
        }

        // Independent verification is explicitly IMDb-only and read-only.
        // Ordinary TMDb search results instead remain TMDb-owned.
        private static MovieSearchCandidate MapTmdbIndependentVerification(Movie candidate)
        {
            var verified = MapTmdbTitle(candidate);
            verified.MetadataSource = string.IsNullOrWhiteSpace(verified.ImdbId)
                ? MovieMetadataSource.Tmdb
                : MovieMetadataSource.Imdb;
            return verified;
        }

        internal static MovieSearchCandidate MapTmdbTitle(Movie candidate)
        {
            return new MovieSearchCandidate
            {
                LookupSource = MovieMetadataSource.Tmdb,
                LookupPremiere = (candidate as MovieSearchCandidate)?.LookupPremiere,
                MetadataSource = MovieMetadataSource.Tmdb,
                ImdbId = Parser.Parser.NormalizeImdbId(candidate.ImdbId),
                TmdbId = candidate.TmdbId,
                Title = candidate.Title,
                OriginalTitle = candidate.OriginalTitle,
                AlternateTitles = candidate.AlternateTitles,
                CleanTitle = candidate.CleanTitle,
                SortTitle = candidate.SortTitle,
                Year = candidate.Year,
                Runtime = candidate.Runtime,
                Overview = candidate.Overview,
                Studio = candidate.Studio,
                OriginalLanguage = candidate.OriginalLanguage,
                Genres = candidate.Genres,
                Images = candidate.Images,
                Keywords = candidate.Keywords,
                InCinemas = candidate.InCinemas,
                PhysicalRelease = candidate.PhysicalRelease,
                DigitalRelease = candidate.DigitalRelease
            };
        }

        internal static Movie MapImdbTitle(ImdbTitleEntry title)
        {
            return new MovieSearchCandidate
            {
                LookupSource = MovieMetadataSource.Imdb,
                PreviewActors = title.Actors ?? new List<string>(),
                ImdbRating = title.Rating,
                ImdbId = ImdbTsvReader.FormatTconst(title.Tconst),
                MetadataSource = MovieMetadataSource.Imdb,
                Title = title.PrimaryTitle,
                OriginalTitle = title.OriginalTitle,
                CleanTitle = title.PrimaryTitle?.CleanMovieTitle(),
                SortTitle = title.PrimaryTitle,
                Year = title.StartYear,
                Runtime = title.RuntimeMinutes,
                Genres = title.Genres ?? new List<string>()
            };
        }

        private static Movie PromoteToImdbOwned(Movie movie)
        {
            movie.ImdbId = Parser.Parser.NormalizeImdbId(movie.ImdbId);
            movie.MetadataSource = MovieMetadataSource.Imdb;
            return movie;
        }
    }
}
