using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MediaVision.Core.MetadataSource.Tmdb;

namespace MediaVision.Core.Movies
{
    internal sealed class MovieImportEvidenceConflictException : Exception
    {
    }

    // One decision's read-only evidence. The compatibility endpoint returns a
    // ranked page (not a pageable API). Never interpret a short alternate-name
    // page as proof that a capped original page was complete.
    internal sealed class MovieImportEvidenceLookup : ITmdbMovieMetadataLookup
    {
        private const int Limit = 20;
        private const int MaxDetails = 6;
        private const int MaxAlternateQueries = 2;
        private readonly ITmdbMovieMetadataLookup _source;
        private readonly Dictionary<(string Term, int? Year, int Limit, bool Dated), List<Movie>> _pages = new();
        private readonly Dictionary<int, Movie> _details = new();
        private readonly Dictionary<string, Movie> _links = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, Movie> _hydrated = new();
        private readonly List<string> _observations = new();

        public bool RecoveryDatedComplete { get; private set; }
        public int RequestCount { get; private set; }

        public MovieImportEvidenceLookup(ITmdbMovieMetadataLookup source)
        {
            _source = source;
        }

        public IEnumerable<string> DescribeLookups()
        {
            foreach (var observation in _observations)
            {
                yield return observation;
            }

            if (_details.Count > 0)
            {
                yield return $"TMDb direct ID lookups: {_details.Count - _details.Values.Count(row => row == null)} returned records, {_details.Values.Count(row => row == null)} unavailable.";
            }

            if (_links.Count > 0)
            {
                yield return $"TMDb lookups by IMDb ID: {_links.Count - _links.Values.Count(row => row == null)} returned records, {_links.Values.Count(row => row == null)} unavailable.";
            }
        }

        public List<Movie> Search(string term, int? year = null, int limit = Limit)
        {
            RequestCount++;
            return _source.Search(term, year, limit);
        }

        private List<Movie> Page(string term, int? year, int limit, bool dated)
        {
            var key = (term, year, limit, dated);
            if (!_pages.TryGetValue(key, out var page))
            {
                RequestCount++;
                page = dated
                    ? _source.SearchDatedImportCandidates(term, year.Value, limit)
                    : _source.SearchImportCandidates(term, year, limit);
                _pages.Add(key, page);
                var search = dated ? $"TMDb year-targeted search ({year}, {term})" : $"TMDb broad search ({term})";
                _observations.Add(page == null
                    ? $"{search}: no valid response."
                    : $"{search}: {page.Count} returned rows (limit {limit}){(page.Count >= limit ? "; limit reached" : string.Empty)}.");
            }

            return page;
        }

        public List<Movie> SearchImportCandidates(string term, int? year = null, int limit = Limit) =>
            Page(term, year, limit, false);

        public List<Movie> SearchDatedImportCandidates(string term, int year, int limit = Limit) =>
            Page(term, year, limit, true);

        public Movie GetByImdbId(string imdbId)
        {
            RequestCount++;
            return _source.GetByImdbId(imdbId);
        }

        public Movie GetByTmdbId(int tmdbId)
        {
            if (!_details.TryGetValue(tmdbId, out var detail))
            {
                RequestCount++;
                detail = _source.GetByTmdbId(tmdbId);
                _details.Add(tmdbId, detail);
            }

            return detail;
        }

        public Movie GetUniqueImportIdentityByImdbId(string imdbId)
        {
            if (!_links.TryGetValue(imdbId, out var linked))
            {
                RequestCount++;
                linked = _source.GetUniqueImportIdentityByImdbId(imdbId);
                _links.Add(imdbId, linked);
            }

            return linked != null && _hydrated.TryGetValue(linked.TmdbId, out var detail)
                ? Enrich(linked, detail)
                : linked;
        }

        private static string Id(Movie row) => Parser.Parser.NormalizeImdbId(row.ImdbId);
        private static bool KnownYear(int year) => year >= 1800 && year <= DateTime.UtcNow.Year + 2;
        private static string Name(string title) => (MovieMetadataSearchService.DecodeTitleAmpersand(title) ?? string.Empty).Trim();
        private static bool SameName(string a, string b) => string.Equals(Name(a), Name(b), StringComparison.OrdinalIgnoreCase);
        private static bool CompatibleName(string a, string b) =>
            string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b) || SameName(a, b);

        private static bool Valid(Movie row) => row != null && row.TmdbId > 0 && !string.IsNullOrWhiteSpace(row.Title);

        // Selection-only evidence, not completeness. Use actual successful
        // pages; invalid rows and unavailable prior detail are never ignored.
        public List<Movie> CappedSelectionEvidence(string term, int year)
        {
            if (!_pages.TryGetValue((term, year, Limit, true), out var dated) ||
                dated == null || dated.Count < Limit ||
                !_pages.TryGetValue((term, null, Limit, false), out var broad) ||
                broad == null || _pages.Values.Any(page => page == null || page.Any(row => !Valid(row))) ||
                _details.Values.Any(row => !Valid(row)) || _links.Values.Any(row => !Valid(row)))
            {
                return null;
            }

            return _pages.Values.SelectMany(page => page).Concat(_details.Values).Concat(_links.Values).ToList();
        }

        private static Movie Enrich(Movie observed, Movie detail)
        {
            if (!Valid(detail) || observed.TmdbId != detail.TmdbId ||
                (Id(observed) != null && Id(observed) != Id(detail)) ||
                (KnownYear(observed.Year) && observed.Year != detail.Year) ||
                !SameName(observed.Title, detail.Title) || !CompatibleName(observed.OriginalTitle, detail.OriginalTitle) ||
                (observed.Runtime > 0 && detail.Runtime > 0 && (observed.Runtime >= 40) != (detail.Runtime >= 40)))
            {
                throw new MovieImportEvidenceConflictException();
            }

            // Fill absent fields only. Retain positive raw evidence and all
            // real aliases; a direct lookup cannot erase a known rival.
            var result = MovieMetadataSearchService.MapTmdbTitle(observed);
            result.ImdbId ??= Id(detail);
            var premiere = (detail as MovieSearchCandidate)?.LookupPremiere;
            if (result.LookupPremiere.HasValue && premiere.HasValue &&
                KnownYear(result.LookupPremiere.Value.Year) && KnownYear(premiere.Value.Year) &&
                result.LookupPremiere.Value.Year != premiere.Value.Year)
            {
                throw new MovieImportEvidenceConflictException();
            }

            if (!result.LookupPremiere.HasValue || !KnownYear(result.LookupPremiere.Value.Year))
            {
                result.LookupPremiere = premiere;
            }

            if (!KnownYear(result.Year) && KnownYear(detail.Year))
            {
                result.Year = detail.Year;
            }

            if (result.Runtime <= 0 && detail.Runtime > 0)
            {
                result.Runtime = detail.Runtime;
            }

            result.OriginalTitle = string.IsNullOrWhiteSpace(result.OriginalTitle) ? detail.OriginalTitle : result.OriginalTitle;
            result.AlternateTitles = (observed.AlternateTitles ?? new List<MovieAlternateTitle>())
                .Concat(detail.AlternateTitles ?? new List<MovieAlternateTitle>())
                .Where(alias => alias != null && !string.IsNullOrWhiteSpace(alias.Title))
                .GroupBy(alias => (alias.Title.ToUpperInvariant(), alias.Language, alias.Types))
                .Select(group => group.First()).ToList();
            return result;
        }

        private static bool Changed(Movie a, Movie b) =>
            a.Year != b.Year || a.Runtime != b.Runtime || Id(a) != Id(b) ||
            (a as MovieSearchCandidate)?.LookupPremiere != (b as MovieSearchCandidate)?.LookupPremiere ||
            !SameName(a.OriginalTitle, b.OriginalTitle) ||
            MovieMetadataSearchService.Names(b).Except(MovieMetadataSearchService.Names(a), StringComparer.OrdinalIgnoreCase).Any();

        private static bool Equivalent(Movie a, Movie b) =>
            a.TmdbId == b.TmdbId && Id(a) == Id(b) && a.Year == b.Year &&
            a.Runtime == b.Runtime && SameName(a.Title, b.Title) &&
            SameName(a.OriginalTitle, b.OriginalTitle) && !Changed(a, b) && !Changed(b, a);

        public bool Recover(string term, int year, IEnumerable<Movie> candidates, Func<Movie, bool> exact, bool allowMergedOverLimit = false)
        {
            if (!_pages.TryGetValue((term, null, Limit, false), out var broad) ||
                broad == null || broad.Any(row => !Valid(row)))
            {
                return false;
            }

            var dated = Page(term, year, Limit, true);
            if (dated == null || dated.Any(row => !Valid(row)))
            {
                return false;
            }

            // Recovery can only produce a BLUE suggestion when the
            // ORIGINAL dated provider page is below its limit. Hydrating
            // records or querying alternate names cannot establish that
            // a saturated original page was complete. Keep its raw
            // evidence for review and avoid these redundant requests.
            if (dated.Count >= Limit)
            {
                _observations.Add("Supplementary TMDb recovery skipped: the original year-targeted response reached its limit.");
                return false;
            }

            var all = broad.Concat(dated).Concat(candidates.Where(Valid)).ToList();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { term };
            var additional = new List<Movie>();
            var alternateCount = 0;

            // Try one equivalent conjunction spelling only when the original
            // dated evidence has no exact lead. Never rescue a capped page,
            // remove words, or discard the original provider observations.
            if (!all.Any(row => exact(row) && row.Year == year))
            {
                var decoded = MovieMetadataSearchService.DecodeTitleAmpersand(term);
                var alternate = decoded.Contains('&')
                    ? Regex.Replace(decoded.Replace("&", " and "), @"\s+", " ").Trim()
                    : Regex.Replace(decoded, @"\band\b", "&", RegexOptions.IgnoreCase);
                if (alternate.Length <= 120 && names.Add(alternate))
                {
                    var page = Page(alternate, year, Limit, true);
                    if (page == null || page.Any(row => !Valid(row)) || page.Count >= Limit)
                    {
                        return false;
                    }

                    alternateCount++;
                    additional.AddRange(page);
                    all.AddRange(page);
                }
            }

            var targets = all.Where(row => (exact(row) && (!KnownYear(row.Year) || Math.Abs(row.Year - year) <= 1)) ||
                (row.Year == year && MovieMetadataSearchService.Names(row).Any(name =>
                    MovieImportDecisionEngine.HasSubtitleMainTitle(term, name))))
                .GroupBy(row => row.TmdbId).ToList();
            if (targets.Count == 0 || targets.Count > MaxDetails)
            {
                return false;
            }

            var alternates = new List<string>();
            var changed = false;
            var hydrated = new Dictionary<int, Movie>();
            foreach (var group in targets)
            {
                var detail = GetByTmdbId(group.Key);
                if (detail == null)
                {
                    // An unavailable direct result is not evidence of absence.
                    return false;
                }

                // Validate every observed record, even when the direct
                // detail supplies no alias. Contradictory subtitle leads
                // must not disappear from the recovery evidence.
                var observations = all.Where(row => row.TmdbId == group.Key).ToList();
                var enriched = observations.Select(row => Enrich(row, detail)).ToList();

                // A shortened subtitle is a discovery lead, not an alias.
                // Only actual direct metadata can establish exact identity.
                if (!group.Any(exact) && !exact(detail))
                {
                    continue;
                }

                for (var index = 0; index < observations.Count; index++)
                {
                    changed |= Changed(observations[index], enriched[index]);
                }

                hydrated[group.Key] = detail;
                if (exact(detail))
                {
                    foreach (var name in new[] { detail.Title, detail.OriginalTitle })
                    {
                        if (!string.IsNullOrWhiteSpace(name) && name.Length <= 120 &&
                            !name.Any(char.IsControl) && names.Add(name))
                        {
                            alternates.Add(name);
                        }
                    }
                }
            }

            // Additional official-title requests supplement the original
            // pages. They never replace them or create new title equivalence.
            if (alternateCount + alternates.Count > MaxAlternateQueries)
            {
                return false;
            }

            foreach (var name in alternates)
            {
                var page = Page(name, year, Limit, true);
                if (page == null || page.Any(row => !Valid(row)))
                {
                    return false;
                }

                // A capped supplementary query is incomplete too.
                if (page.Count >= Limit)
                {
                    return false;
                }

                additional.AddRange(page);
            }

            Movie Hydrate(Movie row) => hydrated.TryGetValue(row.TmdbId, out var detail)
                ? Enrich(row, detail)
                : row;

            List<Movie> Extend(List<Movie> page)
            {
                // Preserve the original raw length (including duplicates).
                // Existing cap checks are deliberately conservative.
                var result = page.Select(Hydrate).ToList();
                foreach (var row in additional.Select(Hydrate))
                {
                    if (!result.Any(existing => Equivalent(existing, row)))
                    {
                        result.Add(row);
                        changed = true;
                    }
                }

                return result;
            }

            var newBroad = Extend(broad);
            var newDated = Extend(dated);

            // Each actual page was checked above. A union of multiple
            // uncapped observations can exceed one page without any
            // individual response being saturated. Keep the stricter
            // legacy cap for independent-provider reconciliation.
            RecoveryDatedComplete = dated.Count < Limit && (allowMergedOverLimit || newDated.Count < Limit);
            if (RecoveryDatedComplete && newDated.Count >= Limit)
            {
                _observations.Add($"Combined dated evidence contains {newDated.Count} rows from individually below-limit provider responses; the combined count is not a provider page cap.");
            }

            if (!changed)
            {
                return false;
            }

            foreach (var item in hydrated)
            {
                _hydrated[item.Key] = item.Value;
            }

            _pages[(term, null, Limit, false)] = newBroad;
            _pages[(term, year, Limit, true)] = newDated;
            return true;
        }
    }
}
