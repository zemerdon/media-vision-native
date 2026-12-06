#pragma warning disable SA1117, SA1500, SA1519, SA1515
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.MetadataSource.Tmdb;
using MediaVision.Core.MetadataSource.Wikidata;

namespace MediaVision.Core.Movies
{
    // Movie-only, lookup-only verdict. No media files, persistence, Series
    // configuration or ranking-based identity selection.
    public sealed class MovieImportMatchDecision
    {
        public string Status { get; set; } = "review";
        public string Reason { get; set; }
        public List<string> ReviewEvidence { get; set; } = new List<string>();
        public List<Movie> Candidates { get; set; } = new List<Movie>();
        public Movie Selected { get; set; }
        public Movie Suggested { get; set; }
        public int? SecondaryRuntimeMinutes { get; set; }
        public bool WikidataPending { get; set; }
        public string WikidataStatus { get; set; }
        public int WikidataRequests { get; set; }
        public int TmdbEvidenceRequests { get; set; }
        public long LookupDurationMs { get; set; }
    }

    public static class MovieImportDecisionEngine
    {
        private const int MaxRivals = 24;
        private const int SearchLimit = 20;
        private const int MaxBridgeTerms = 4;
        private static string Id(string id) => Parser.Parser.NormalizeImdbId(id);
        private static string Id(ImdbTitleEntry entry) => ImdbTsvReader.FormatTconst(entry.Tconst);
        private static bool KnownYear(int year) => year >= 1800 && year <= DateTime.UtcNow.Year + 2;
        private static string Key(string name) => MovieMetadataSearchService.ExactTitleKey(name);
        private static string RivalKey(string name) => WholeTitleKey(name);
        private static string WithoutArticle(string name) => WholeTitleKey(Regex.Replace(
            (name ?? string.Empty).Trim(), @"^(?:the|an|a)\s+", string.Empty, RegexOptions.IgnoreCase));
        private static int? ReportedPremiereYear(Movie row)
        {
            var date = (row as MovieSearchCandidate)?.LookupPremiere;
            return date.HasValue && KnownYear(date.Value.Year) ? date.Value.Year : null;
        }

        // The compatibility feed exposes a single premiere event without
        // country or original-worldwide provenance. An event after its
        // own catalogue year cannot establish an alternative original
        // release year or veto a separately corroborated catalogue year.
        // Earlier evidence remains subject to the existing strict gates.
        private static int? PremiereYear(Movie row)
        {
            var premiere = ReportedPremiereYear(row);
            return premiere.HasValue && KnownYear(row.Year) && premiere.Value > row.Year ? null : premiere;
        }

        private static IEnumerable<string> Names(Movie row) => MovieMetadataSearchService.Names(row);
        private static bool IsMovieType(string type) => type is "movie" or "tvMovie" or "video" or "short" or "tvShort" or "tvSpecial";

        // A non-contiguous shortened official title may represent another
        // production. A complete contiguous title inside a longer subtitle
        // is not equivalent evidence (e.g. companion films). Neither relation
        // creates a positive alias or independently confirms an identity.
        private static bool LongerPlausibleTitle(string term, Movie row)
        {
            string[] Words(string name) => Regex.Matches(
                (MovieMetadataSearchService.DecodeTitleAmpersand(name) ?? string.Empty).Trim().Replace("&", " and "),
                @"[\p{L}\p{M}\p{Nd}]+").Select(match => Key(match.Value)).Where(word => word.Length > 0 && word != "and").ToArray();
            var query = Words(term);
            if (query.Length < 2)
            {
                return false;
            }

            foreach (var name in Names(row))
            {
                var words = Words(name);
                if (words.Length <= query.Length || Enumerable.Range(0, words.Length - query.Length + 1)
                    .Any(start => words.Skip(start).Take(query.Length).SequenceEqual(query)))
                {
                    continue;
                }

                var index = 0;
                foreach (var word in words)
                {
                    if (word == query[index] && ++index == query.Length)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Runtime is supporting evidence only: there is no minimum runtime
        // for the selected production. A known, materially shorter rival
        // is weaker preview evidence, not an exclusion from verification.
        private static bool MateriallyShorter(int rival, int selected) =>
            rival > 0 && selected > 0 && rival * 2L < selected;

        private static bool IsFeature(Movie row) => row.Runtime >= 40;
        private static bool IsKnownShort(Movie row) => row.Runtime > 0 && row.Runtime < 40;

        private static bool CorroboratedRuntime(Movie imdb, Movie tmdb) =>
            imdb.Runtime > 0 && tmdb.Runtime > 0 && Math.Abs(imdb.Runtime - tmdb.Runtime) <= Math.Max(5, imdb.Runtime / 10);

        // The linked candidate's ownership changes only for this prospective
        // import. All existing library records retain their persisted owner.
        private static Movie Owned(Movie imdb, Movie tmdb, MovieMetadataSource owner)
        {
            var selected = owner == MovieMetadataSource.Tmdb ? tmdb : imdb;
            selected.MetadataSource = owner;
            selected.ImdbId = imdb.ImdbId;
            selected.TmdbId = tmdb.TmdbId;
            return selected;
        }

        internal static string WholeTitleKey(string name)
        {
            var text = string.Concat((MovieMetadataSearchService.DecodeTitleAmpersand(name) ?? string.Empty).Normalize(NormalizationForm.FormKD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
            text = Regex.Replace(text.Replace("&", " and "), @"['’‘](?=\p{L})", string.Empty);
            return string.Join(" ", Regex.Matches(text, @"[\p{L}\p{N}]+").Select(match => match.Value)).ToLowerInvariant();
        }

        internal static bool HasSubtitleMainTitle(string term, string title)
        {
            var key = WholeTitleKey(term);
            if (key.Length == 0 || string.IsNullOrWhiteSpace(title))
            {
                return false;
            }

            var separator = Regex.Match(title, @":|\s+[-–—]\s+");
            return separator.Success && separator.Index > 0 && separator.Index < title.Length - separator.Length &&
                WholeTitleKey(title[..separator.Index]) == key;
        }

        private static bool CanonicalWholeTitle(Movie row, string key) =>
            WholeTitleKey(row.Title) == key || WholeTitleKey(row.OriginalTitle) == key;

        // A nearby dated canonical film can be stronger than a same-year
        // alias-only production or a record lacking its secondary identity.
        // Keep the exact-year option for manual review, never substitute the
        // other year or claim that either production has been verified.
        private static bool HasAdjacentCanonicalRival(Movie lead, IEnumerable<Movie> rows, string key) =>
            rows.Any(row => row.TmdbId != lead.TmdbId &&
                KnownYear(row.Year) && Math.Abs(row.Year - lead.Year) == 1 &&
                CanonicalWholeTitle(row, key) && Id(row.ImdbId) != null && row.Runtime > 0 &&
                (Id(lead.ImdbId) == null ||
                 (!CanonicalWholeTitle(lead, key) &&
                  !MateriallyShorter(row.Runtime, lead.Runtime))));

        // The Series engine distinguishes a linked production whose known
        // dates all lie on the same distant side of the physical year.
        // This proves a rival is not the requested production; it never
        // permits a date tolerance for the selected production.
        private static bool IsDistantDatedRival(int physicalYear, Movie indexed, Movie linked, IEnumerable<Movie> observed)
        {
            if (!KnownYear(indexed.Year) || !KnownYear(linked.Year) ||
                Math.Abs(indexed.Year - physicalYear) <= 2 || Id(indexed.ImdbId) == null ||
                linked.TmdbId <= 0 || Id(linked.ImdbId) != Id(indexed.ImdbId))
            {
                return false;
            }

            var direction = Math.Sign(indexed.Year - physicalYear);
            bool Distant(int value) => KnownYear(value) && (value - physicalYear) * direction > 2;
            var names = Names(indexed).Concat(Names(linked)).Select(WholeTitleKey)
                .Where(name => name.Length > 0).ToHashSet(StringComparer.Ordinal);
            bool Agrees(Movie row) => row != null && row.TmdbId == linked.TmdbId &&
                Id(row.ImdbId) == Id(indexed.ImdbId) && row.Year == linked.Year && Distant(row.Year) &&
                (PremiereYear(row) is not int premiere || Distant(premiere)) &&
                Names(row).Any(name => names.Contains(WholeTitleKey(name)));

            return Agrees(linked) && observed.Where(row => row.TmdbId == linked.TmdbId ||
                Id(row.ImdbId) == Id(indexed.ImdbId)).All(Agrees);
        }

        // Standalone discovery is useful, but never independent proof.
        // A suggestion is not verification. The UI may preview it in All
        // mode, but explicit Import remains required. Never call a disabled provider.
        private static string DescribeEvidence(Movie row) =>
            $"{row.Title} ({(KnownYear(row.Year) ? row.Year.ToString(CultureInfo.InvariantCulture) : "year unknown")}), " +
            $"{(row.Runtime > 0 ? $"{row.Runtime} min" : "runtime unknown")}, TMDb {(row.TmdbId > 0 ? row.TmdbId.ToString(CultureInfo.InvariantCulture) : "unlinked")}, IMDb {Id(row.ImdbId) ?? "unlinked"}";

        private static MovieImportMatchDecision Standalone(string term, int? year,
            MovieMetadataPreferences preferences, IMovieImdbMetadataLookup imdb,
            ITmdbMovieMetadataLookup tmdb, Func<List<Movie>> manualLookup, bool includeShortFilms,
            Func<string, MovieImdbIdentityCohort> readCohort = null)
        {
            readCohort ??= imdb.GetMovieIdentityCohort;
            var result = new MovieImportMatchDecision { Reason = "independent_provider_disabled" };
            var key = WholeTitleKey(term);
            bool Exact(Movie row) => Names(row).Any(name => WholeTitleKey(name) == key);
            bool SameYear(int date) => year.HasValue && date == year.Value;
            Movie suggested = null;

            if (preferences.PrimarySource == MovieMetadataSource.Tmdb && preferences.TmdbEnabled)
            {
                // Ask for the actual title/year first. The compatibility
                // provider narrows this response; broad evidence remains
                // necessary to detect a competing or contradictory identity.
                var dated = year.HasValue ? tmdb.SearchDatedImportCandidates(term, year.Value, SearchLimit) : new List<Movie>();
                if (dated == null)
                {
                    result.Status = "failed";
                    result.Reason = "provider_unavailable";
                    return result;
                }

                var raw = tmdb.SearchImportCandidates(term, null, SearchLimit);
                if (raw == null)
                {
                    result.Status = "failed";
                    result.Reason = "provider_unavailable";
                    return result;
                }

                // Broad and dated results are complementary. Never discard
                // a visible conflicting ID just because the dated query is
                // narrower. Only collapse equivalent same-provider records.
                var combined = raw.Concat(dated).ToList();
                result.Candidates = combined.Where(row => row != null && row.TmdbId > 0)
                    .Select(MovieMetadataSearchService.MapTmdbTitle).Cast<Movie>().ToList();
                if (combined.Count != result.Candidates.Count || dated.Count >= SearchLimit)
                {
                    result.Reason = "incomplete_candidate_page";
                    if (combined.Count != result.Candidates.Count)
                    {
                        result.ReviewEvidence.Add($"TMDb returned {combined.Count - result.Candidates.Count} invalid candidate rows.");
                    }

                    if (dated.Count >= SearchLimit)
                    {
                        result.ReviewEvidence.Add($"The year-targeted TMDb response reached its {SearchLimit}-result limit; additional productions may be missing.");
                    }

                    return result;
                }

                var rows = result.Candidates;
                if (rows.GroupBy(row => row.TmdbId).Any(group => group.Select(row => (Id(row.ImdbId), row.Year, row.Title, row.OriginalTitle)).Distinct().Count() != 1 ||
                        (!includeShortFilms && group.Select(row => row.Runtime).Where(runtime => runtime > 0).Select(runtime => runtime >= 40).Distinct().Count() > 1)) ||
                    rows.Where(row => Id(row.ImdbId) != null).GroupBy(row => Id(row.ImdbId)).Any(group => group.Select(row => row.TmdbId).Distinct().Count() != 1))
                {
                    result.Reason = "provider_identity_conflict";
                    return result;
                }

                // Preserve aliases supplied by either actual response.
                result.Candidates = rows.GroupBy(row => row.TmdbId).Select(group =>
                {
                    var row = group.First();
                    row.AlternateTitles = group.SelectMany(item => item.AlternateTitles ?? new List<MovieAlternateTitle>())
                        .Where(alias => alias != null && !string.IsNullOrWhiteSpace(alias.Title))
                        .GroupBy(alias => (alias.Title.ToUpperInvariant(), alias.Language, alias.Types)).Select(aliases => aliases.First()).ToList();
                    return row;
                }).ToList();
                var allExact = result.Candidates.Where(row => SameYear(row.Year) && Exact(row)).ToList();
                var exact = includeShortFilms ? allExact : allExact.Where(row => !IsKnownShort(row)).ToList();
                var featurePreference = !includeShortFilms && allExact.Any(IsKnownShort);
                var rivals = exact.Count == 1 ? result.Candidates.Where(row =>
                    row.TmdbId != exact[0].TmdbId && SameYear(row.Year) &&
                    (Names(row).Any(name => RivalKey(name) == RivalKey(term)) ||
                     (LongerPlausibleTitle(term, row) && (!CanonicalWholeTitle(exact[0], key) || !IsFeature(exact[0])))) &&
                    !(includeShortFilms ? MateriallyShorter(row.Runtime, exact[0].Runtime) : IsKnownShort(row))).ToList() : new List<Movie>();
                if (exact.Count > 1 || rivals.Count > 0)
                {
                    result.Reason = "competing_identities";
                    var competing = exact.Concat(rivals).ToList();
                    result.ReviewEvidence.Add($"{competing.Count} distinct TMDb candidates remain eligible or potentially competing after title/year checks.");
                    result.ReviewEvidence.AddRange(competing.Take(6).Select(DescribeEvidence));
                    if (competing.Count > 6)
                    {
                        result.ReviewEvidence.Add($"{competing.Count - 6} further competing records.");
                    }

                    return result;
                }

                if (exact.Count == 1)
                {
                    var lead = exact[0];
                    if (!CanonicalWholeTitle(lead, key) && result.Candidates.Any(row =>
                        row.TmdbId != lead.TmdbId && Exact(row) && !KnownYear(row.Year) &&
                        (includeShortFilms || !IsKnownShort(row))))
                    {
                        result.Reason = "unknown_year_identity_conflict";
                        result.ReviewEvidence.Add("An alias-only match has an unresolved exact-title production with an unknown year.");
                        return result;
                    }

                    if (HasAdjacentCanonicalRival(lead, result.Candidates, key))
                    {
                        result.Reason = "provider_year_conflict";
                        return result;
                    }

                    if (featurePreference)
                    {
                        var undated = result.Candidates.Where(row => row.TmdbId != lead.TmdbId && Exact(row) &&
                            !KnownYear(row.Year) && !IsKnownShort(row)).ToList();
                        if (undated.Any(row => row.Runtime > 0 || dated.Any(item => item.TmdbId == row.TmdbId)) ||
                            (undated.Count > 0 && (!CanonicalWholeTitle(lead, key) || !IsFeature(lead))))
                        {
                            result.Reason = "unknown_year_identity_conflict";
                            result.ReviewEvidence.Add("Feature preference cannot resolve an exact-title rival with unknown year and unconfirmed feature eligibility.");
                            result.ReviewEvidence.AddRange(undated.Take(6).Select(DescribeEvidence));
                            return result;
                        }

                        result.ReviewEvidence.AddRange(undated.Take(6).Select(row =>
                            $"Undated exact-title rival without known runtime remains unresolved: {DescribeEvidence(row)}. The dated feature is suggested only."));
                    }

                    if ((raw.Count >= SearchLimit || featurePreference) && !dated.Any(row => row.TmdbId == lead.TmdbId && SameYear(row.Year) && Exact(row) && (!featurePreference || IsFeature(row))))
                    {
                        result.Reason = "incomplete_candidate_page";
                        result.ReviewEvidence.Add($"Year-targeted TMDb search did not corroborate candidate {DescribeEvidence(lead)}.");
                        return result;
                    }

                    var detail = tmdb.GetByTmdbId(lead.TmdbId);
                    if (detail == null)
                    {
                        result.Reason = "independent_identity_unverified";
                        result.ReviewEvidence.Add($"Direct TMDb detail unavailable for {DescribeEvidence(lead)}.");
                        return result;
                    }

                    if (detail.TmdbId != lead.TmdbId || detail.Year != lead.Year || Id(detail.ImdbId) != Id(lead.ImdbId) || !Exact(detail))
                    {
                        result.Reason = "provider_identity_conflict";
                        result.ReviewEvidence.Add($"Search record: {DescribeEvidence(lead)}. Direct detail: {DescribeEvidence(detail)}.");
                        return result;
                    }

                    if (year.HasValue && ((PremiereYear(detail) is int premiere && premiere != year.Value) ||
                        (PremiereYear(lead) is int observedPremiere && observedPremiere != year.Value)))
                    {
                        result.Reason = "provider_year_conflict";
                        result.ReviewEvidence.Add($"Original premiere evidence differs from folder year {year.Value}: {DescribeEvidence(detail)}; premiere {PremiereYear(detail)?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}.");
                        return result;
                    }

                    if (!includeShortFilms && (!IsFeature(lead) || !IsFeature(detail)))
                    {
                        result.Reason = "feature_length_required";
                        result.ReviewEvidence.Add($"Search record: {DescribeEvidence(lead)}. Direct detail: {DescribeEvidence(detail)}.");
                        return result;
                    }

                    if (featurePreference)
                    {
                        result.Reason = "feature_length_preview";
                    }

                    suggested = lead;
                }
                else if (!includeShortFilms && allExact.Count > 0)
                {
                    result.Reason = "feature_length_required";
                }
                else if (year.HasValue && result.Candidates.Any(Exact))
                {
                    result.Reason = "year_mismatch";
                }
                else if (result.Candidates.Count == 0)
                {
                    result.Reason = "no_candidates";
                }
                else if (year.HasValue)
                {
                    result.Reason = "title_mismatch";
                    result.ReviewEvidence.Add("The provider returned related titles, but none establishes an exact official title or alias for this folder. Use an explicit official-title or manual ID search.");
                }
            }
            else if (preferences.PrimarySource == MovieMetadataSource.Imdb && preferences.ImdbEnabled)
            {
                var cohort = readCohort(term);
                if (cohort == null || !cohort.Complete || cohort.Candidates == null ||
                    cohort.IndexedMovies <= 0 || cohort.IndexedAliases < 0 ||
                    string.IsNullOrWhiteSpace(cohort.GenerationId))
                {
                    result.Candidates = manualLookup() ?? new List<Movie>();
                    result.Reason = "incomplete_candidate_page";
                    result.ReviewEvidence.Add("IMDb identity cohort is unavailable or does not report a complete index generation.");
                    return result;
                }

                if (cohort.Candidates.Any(row => row == null || row.Tconst <= 0 || !IsMovieType(row.TitleType)) ||
                    cohort.Candidates.GroupBy(Id).Any(group => group.Select(row => (row.StartYear, row.PrimaryTitle, row.OriginalTitle, row.TitleType)).Distinct().Count() != 1))
                {
                    result.Reason = "provider_identity_conflict";
                    return result;
                }

                result.Candidates = cohort.Candidates.GroupBy(Id).Select(group => group.First())
                    .Select(MovieMetadataSearchService.MapImdbTitle).ToList();
                // Every same-year cohort member is a potential rival,
                // including one discovered by an alias not yet hydrated.
                var plausible = result.Candidates.Where(row => (!year.HasValue || SameYear(row.Year)) &&
                    (includeShortFilms || !IsKnownShort(row))).ToList();
                foreach (var row in plausible.Where(row => !Exact(row) &&
                    Names(row).Any(name => WithoutArticle(name) == WithoutArticle(term))).ToList())
                {
                    var aliases = imdb.GetImportAlternateTitles(row.ImdbId);
                    if (aliases != null && aliases.All(alias => alias != null))
                    {
                        row.AlternateTitles = aliases.Select(alias => new MovieAlternateTitle { Title = alias.Title, Ordering = alias.Ordering }).ToList();
                        if (!Exact(row))
                        {
                            plausible.Remove(row);
                        }
                    }
                }

                if (plausible.Count == 1 && (year.HasValue ? plausible[0].Year == year.Value :
                    result.Candidates.Count == 1 && KnownYear(plausible[0].Year) && IsFeature(plausible[0])))
                {
                    var row = plausible[0];
                    if (!Exact(row))
                    {
                        var aliases = imdb.GetImportAlternateTitles(row.ImdbId);
                        if (aliases != null && aliases.All(alias => alias != null))
                        {
                            row.AlternateTitles = aliases.Where(alias => !string.IsNullOrWhiteSpace(alias.Title))
                                .Select(alias => new MovieAlternateTitle { Title = alias.Title, Ordering = alias.Ordering }).ToList();
                        }
                    }

                    if (Exact(row))
                    {
                        var final = readCohort(term);
                        if (final == null || !final.Complete || final.GenerationId != cohort.GenerationId ||
                            final.IndexedMovies != cohort.IndexedMovies || final.IndexedAliases != cohort.IndexedAliases ||
                            final.Candidates == null || final.Candidates.Any(entry => entry == null) ||
                            !final.Candidates.Select(Id).OrderBy(id => id, StringComparer.Ordinal)
                                .SequenceEqual(cohort.Candidates.Select(Id).OrderBy(id => id, StringComparer.Ordinal)))
                        {
                            result.Reason = "incomplete_candidate_page";
                            return result;
                        }

                        suggested = row;
                        if (!year.HasValue)
                        {
                            result.Reason = "yearless_identity_preview";
                            result.ReviewEvidence.Add("The complete, unchanged IMDb title cohort contains one known feature identity with a known catalogue year. No folder year was inferred.");
                        }
                    }
                }
            }
            else
            {
                result.Reason = "invalid_provider_configuration";
                return result;
            }

            if (suggested != null && (Id(suggested.ImdbId) != null ||
                (suggested.MetadataSource == MovieMetadataSource.Tmdb && suggested.TmdbId > 0)))
            {
                result.Suggested = suggested;
                result.Candidates.Remove(suggested);
                result.Candidates.Insert(0, suggested);
            }

            return result;
        }

        // A quoted search is another ranked observation, not proof that
        // the original capped response was complete. Only an uncapped,
        // corroborating narrower response can support this BLUE-only path.
        private static void TryStandaloneRankedPreview(string term, int? year,
            MovieImportEvidenceLookup tmdb, MovieImportMatchDecision decision, bool includeShortFilms)
        {
            var key = WholeTitleKey(term);
            bool Valid(Movie row) => row != null && row.TmdbId > 0 && !string.IsNullOrWhiteSpace(row.Title);
            bool Exact(Movie row) => Names(row).Any(name => WholeTitleKey(name) == key);
            bool Original(Movie row) => !string.IsNullOrWhiteSpace(row.OriginalTitle) &&
                WholeTitleKey(row.OriginalTitle) == key;
            bool Relevant(Movie row) => Exact(row) || LongerPlausibleTitle(term, row);
            var broad = tmdb.SearchImportCandidates(term, null, SearchLimit);
            if (broad == null || broad.Any(row => !Valid(row)))
            {
                return;
            }

            var dated = year.HasValue ? tmdb.SearchDatedImportCandidates(term, year.Value, SearchLimit) : broad;
            if (dated == null || dated.Any(row => !Valid(row)))
            {
                return;
            }

            var narrow = dated;
            if (year.HasValue)
            {
                if (dated.Count < SearchLimit || term.Contains('"') || term.Length > 118)
                {
                    return;
                }

                narrow = tmdb.SearchDatedImportCandidates("\"" + term + "\"", year.Value, SearchLimit);
                if (narrow == null)
                {
                    decision.Status = "failed";
                    decision.Reason = "provider_unavailable";
                    return;
                }

                // Retain the narrower observations even when they cannot
                // support selection; new rivals must remain available for review.
                decision.Candidates.AddRange(narrow.Where(Valid).Select(MovieMetadataSearchService.MapTmdbTitle));
                if (narrow.Count >= SearchLimit || narrow.Any(row => !Valid(row)))
                {
                    return;
                }
            }
            else if (broad.Count >= SearchLimit)
            {
                return;
            }

            var observed = broad.Concat(dated).Concat(narrow).ToList();
            if (observed.GroupBy(row => row.TmdbId).Any(group =>
                group.Select(row => (Id(row.ImdbId), row.Year, row.Title, row.OriginalTitle)).Distinct().Count() != 1) ||
                observed.Where(row => Id(row.ImdbId) != null).GroupBy(row => Id(row.ImdbId))
                    .Any(group => group.Select(row => row.TmdbId).Distinct().Count() != 1))
            {
                decision.Reason = "provider_identity_conflict";
                return;
            }

            var groups = observed.Where(Relevant).GroupBy(row => row.TmdbId)
                .Where(group => group.Any(row => !year.HasValue || !KnownYear(row.Year) ||
                    Math.Abs(row.Year - year.Value) <= 2 || PremiereYear(row) == year.Value)).ToList();
            if (groups.Count == 0 || groups.Count > 6)
            {
                return;
            }

            var details = new List<Movie>();
            foreach (var group in groups)
            {
                var detail = tmdb.GetByTmdbId(group.Key);
                if (!Valid(detail))
                {
                    return;
                }

                if (group.Any(row => row.Year != detail.Year || Id(row.ImdbId) != Id(detail.ImdbId) ||
                    row.TmdbId != detail.TmdbId || WholeTitleKey(row.Title) != WholeTitleKey(detail.Title) ||
                    WholeTitleKey(row.OriginalTitle) != WholeTitleKey(detail.OriginalTitle) ||
                    (ReportedPremiereYear(row).HasValue && ReportedPremiereYear(row) != ReportedPremiereYear(detail)) ||
                    (row.Runtime > 0 && detail.Runtime > 0 && IsFeature(row) != IsFeature(detail)) ||
                    (Exact(row) && !Exact(detail))))
                {
                    decision.Reason = "provider_identity_conflict";
                    return;
                }

                details.Add(MovieMetadataSearchService.MapTmdbTitle(detail));
            }

            // Missing runtime or year is not negative evidence.
            var eligible = details.Where(row => (includeShortFilms || !IsKnownShort(row)) &&
                (!year.HasValue || !KnownYear(row.Year) || row.Year == year.Value ||
                    PremiereYear(row) == year.Value)).ToList();
            if (eligible.Count != 1)
            {
                return;
            }

            var lead = eligible[0];
            if (!Original(lead) || !KnownYear(lead.Year) || !IsFeature(lead) ||
                (PremiereYear(lead) is int premiere && premiere != lead.Year) ||
                (year.HasValue && lead.Year != year.Value) ||
                HasAdjacentCanonicalRival(lead, details, key))
            {
                return;
            }

            bool Corroborates(Movie row) => row.TmdbId == lead.TmdbId && row.Year == lead.Year &&
                Id(row.ImdbId) == Id(lead.ImdbId) && Original(row) && IsFeature(row);
            if (!dated.Any(Corroborates) || !narrow.Any(Corroborates) ||
                (!year.HasValue && details.Count != 1))
            {
                return;
            }

            decision.Candidates = new[] { lead }.Concat(observed.Select(MovieMetadataSearchService.MapTmdbTitle))
                .Concat(details).ToList();
            decision.Suggested = lead;
            decision.Selected = null;
            decision.Status = "review";
            decision.Reason = year.HasValue ? "supplemental_evidence_preview" : "yearless_identity_preview";
            decision.ReviewEvidence.Add(year.HasValue
                ? $"Original dated search was capped; a separate quoted search below the limit and direct metadata agree on {DescribeEvidence(lead)}. Other observed rivals retained; catalogue completeness is not established."
                : $"One exact original-title feature identity in the uncapped search agrees with direct metadata: {DescribeEvidence(lead)}. No folder year was inferred.");
        }

        public static MovieImportMatchDecision Decide(string term, int? year, MovieMetadataPreferences preferences,
            IMovieImdbMetadataLookup imdb, ITmdbMovieMetadataLookup tmdb, Func<List<Movie>> manualLookup, bool includeShortFilms = true, IWikidataMovieLookup wikidata = null,
            bool deferWikidata = false, CancellationToken cancellationToken = default)
        {
            var clock = Stopwatch.StartNew();
            cancellationToken.ThrowIfCancellationRequested();
            var lookup = new MovieImportEvidenceLookup(tmdb);
            var decision = ApplyFeaturePreference(DecideCore(term, year, preferences, imdb, lookup, manualLookup, includeShortFilms), term, year, preferences, imdb, lookup, includeShortFilms);

            if (preferences.TmdbEnabled && !preferences.ImdbEnabled &&
                preferences.PrimarySource == MovieMetadataSource.Tmdb &&
                decision.Status == "review" && decision.Selected == null && decision.Suggested == null &&
                ((year.HasValue && decision.Reason == "incomplete_candidate_page") ||
                 (!year.HasValue && decision.Reason == "independent_provider_disabled")))
            {
                try
                {
                    TryStandaloneRankedPreview(term, year, lookup, decision, includeShortFilms);
                }
                catch (TmdbMetadataServiceException)
                {
                    decision.Status = "failed";
                    decision.Reason = "provider_unavailable";
                }
            }

            // Recovery is a bounded second pass, never a replacement for
            // the normal identity gates or a way to promote a BLUE to GREEN.
            if (preferences.TmdbEnabled && year.HasValue && decision.Status == "review" &&
                decision.Selected == null && decision.Suggested == null &&
                decision.Reason is "incomplete_candidate_page" or "competing_identities" or
                    "unknown_year_identity_conflict" or "independent_identity_unverified" or
                    "additional_identity_unverified" or "requires_manual_review" or
                    "feature_length_required" or "year_mismatch" or "no_candidates" or "title_mismatch")
            {
                try
                {
                    var key = WholeTitleKey(term);
                    if (lookup.Recover(term, year.Value, decision.Candidates,
                        row => Names(row).Any(name => WholeTitleKey(name) == key)))
                    {
                        decision = ApplyFeaturePreference(DecideCore(term, year, preferences, imdb, lookup, manualLookup, includeShortFilms), term, year, preferences, imdb, lookup, includeShortFilms);
                        if ((decision.Selected ?? decision.Suggested) is Movie recovered)
                        {
                            bool SameIdentity(Movie row) =>
                                (recovered.TmdbId > 0 && row.TmdbId == recovered.TmdbId) ||
                                (Id(recovered.ImdbId) != null && Id(row.ImdbId) == Id(recovered.ImdbId));
                            var unresolvedRival = preferences.ImdbEnabled && decision.Candidates.Any(row =>
                                !SameIdentity(row) && !KnownYear(row.Year) &&
                                Names(row).Any(name => WholeTitleKey(name) == key) &&
                                (includeShortFilms || !IsKnownShort(row)));
                            var credible = lookup.RecoveryDatedComplete &&
                                (!preferences.ImdbEnabled || CanonicalWholeTitle(recovered, key)) && !unresolvedRival;
                            decision.Selected = null;
                            decision.Status = "review";
                            decision.Suggested = credible ? recovered : null;
                            decision.Reason = credible ? (decision.SecondaryRuntimeMinutes.HasValue
                                ? "secondary_runtime_preview" : "supplemental_evidence_preview") :
                                unresolvedRival ? "unknown_year_identity_conflict" :
                                !lookup.RecoveryDatedComplete ? "incomplete_candidate_page" : "requires_manual_review";
                            if (!credible)
                            {
                                decision.SecondaryRuntimeMinutes = null;
                                decision.ReviewEvidence.Add("Supplementary evidence did not resolve all competing identities or establish a canonical title.");
                            }
                        }
                    }
                }
                catch (MovieImportEvidenceConflictException)
                {
                    decision.Reason = "provider_identity_conflict";
                }
                catch (TmdbMetadataServiceException)
                {
                    decision.Status = "failed";
                    decision.Reason = "provider_unavailable";
                }
            }

            if (preferences.TmdbEnabled && year.HasValue && decision.Status == "review" &&
                decision.Suggested == null && decision.Selected == null &&
                decision.Reason is "year_mismatch" or "provider_year_conflict" or "competing_identities" or
                    "requires_manual_review" or "unknown_year_identity_conflict" or "additional_identity_unverified")
            {
                try
                {
                    TryOriginalEvidencePreview(term, year.Value, preferences, imdb, lookup, decision, includeShortFilms);
                }
                catch (MovieImportEvidenceConflictException)
                {
                    decision.Reason = "provider_identity_conflict";
                }
                catch (Exception ex) when (ex is TmdbMetadataServiceException or ImdbMetadataServiceException)
                {
                    decision.Status = "failed";
                    decision.Reason = "provider_unavailable";
                }
            }

            var wikidataStatus = preferences.WikidataEnabled ? "not_needed" : "disabled";
            var wikiRequests = 0;
            var shouldDiscover = preferences.WikidataEnabled && wikidata != null && (decision.Status is "review" or "unmatched") &&
                decision.Selected == null && decision.Suggested == null && decision.Reason != "invalid_physical_evidence";
            if (shouldDiscover && deferWikidata)
            {
                decision.WikidataPending = true;
                wikidataStatus = "pending";
            }
            else if (shouldDiscover)
            {
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var review = wikidata.Search(term, year, cancellationToken);
                    wikidataStatus = review?.Status ?? "provider_unavailable";
                    wikiRequests = review?.Requests ?? 0;
                    cancellationToken.ThrowIfCancellationRequested();
                    if (review != null)
                    {
                        decision.ReviewEvidence.AddRange(review.Describe());
                        var canRecover = year.HasValue && (decision.Reason is "no_candidates" or "title_mismatch" or "year_mismatch" or "requires_manual_review" or
                            "independent_identity_unverified" or "additional_identity_unverified" or "independent_provider_disabled");
                        if (canRecover)
                        {
                            MovieImportMatchDecision recovered = null;
                            var recoveredId = 0;
                            string recoveredImdbId = null;
                            if (preferences.TmdbEnabled && lookup.RecoverWikidata(term, year.Value, review,
                                row => Names(row).Any(name => WholeTitleKey(name) == WholeTitleKey(term)), out recoveredId))
                            {
                                recovered = ApplyFeaturePreference(DecideCore(term, year, preferences, imdb, lookup, manualLookup, includeShortFilms),
                                    term, year, preferences, imdb, lookup, includeShortFilms);
                            }
                            else if (preferences.ImdbEnabled && !preferences.TmdbEnabled)
                            {
                                recovered = RecoverWikidataImdb(term, year.Value, preferences, imdb, lookup, manualLookup, review, includeShortFilms, out recoveredImdbId);
                            }

                            if (recovered != null)
                            {
                                var candidate = recovered.Selected ?? recovered.Suggested;
                                var observations = decision.Candidates.Concat(recovered.Candidates).ToList();
                                bool SameIdentity(Movie row) =>
                                    (candidate.TmdbId > 0 && row.TmdbId == candidate.TmdbId) ||
                                    (Id(candidate.ImdbId) != null && Id(row.ImdbId) == Id(candidate.ImdbId));
                                if (candidate != null &&
                                    (recoveredId > 0 ? candidate.TmdbId == recoveredId : recoveredImdbId != null && Id(candidate.ImdbId) == recoveredImdbId) &&
                                    candidate.Year == year.Value && Names(candidate).Any(name => WholeTitleKey(name) == WholeTitleKey(term)) &&
                                    !observations.Any(row =>
                                        (SameIdentity(row) && ((KnownYear(row.Year) && row.Year != year.Value) ||
                                            (candidate.TmdbId > 0 && row.TmdbId > 0 && row.TmdbId != candidate.TmdbId) ||
                                            (Id(candidate.ImdbId) != null && Id(row.ImdbId) != null && Id(candidate.ImdbId) != Id(row.ImdbId)))) ||
                                        (!SameIdentity(row) && (!KnownYear(row.Year) || row.Year == year.Value || PremiereYear(row) == year.Value) &&
                                            (Names(row).Any(name => WholeTitleKey(name) == WholeTitleKey(term)) || LongerPlausibleTitle(term, row)))))
                                {
                                    recovered.ReviewEvidence.InsertRange(0, decision.ReviewEvidence);
                                    recovered.ReviewEvidence.Add("Wikidata-assisted provider recovery: direct enabled-provider identity and actual official-title search corroborated the suggestion. Review before importing.");
                                    recovered.Candidates.AddRange(decision.Candidates);
                                    recovered.Selected = null;
                                    recovered.Suggested = candidate;
                                    recovered.Status = "review";
                                    recovered.Reason = "wikidata_recovery_preview";
                                    decision = recovered;
                                }
                                else
                                {
                                    decision.Candidates.AddRange(recovered.Candidates);
                                    decision.ReviewEvidence.AddRange(recovered.ReviewEvidence);
                                    decision.ReviewEvidence.Add("Wikidata discovery did not satisfy the existing provider identity gates.");
                                    if (recovered.Status == "failed" || recovered.Reason is "provider_identity_conflict" or "provider_year_conflict" or "competing_identities" or "incomplete_candidate_page")
                                    {
                                        decision.Status = recovered.Status;
                                        decision.Reason = recovered.Reason;
                                    }
                                }
                            }
                        }
                    }
                }
                catch (MovieImportEvidenceConflictException)
                {
                    decision.Reason = "provider_identity_conflict";
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    wikidataStatus = "provider_unavailable";
                    decision.ReviewEvidence.Add("Wikidata-assisted lookup unavailable; no new match was accepted.");
                }
            }

            if (year.HasValue && (decision.Selected ?? decision.Suggested) is Movie match &&
                decision.Candidates.Any(row => ((match.TmdbId > 0 && row.TmdbId == match.TmdbId) ||
                    (Id(match.ImdbId) != null && Id(row.ImdbId) == Id(match.ImdbId))) &&
                    PremiereYear(row) is int premiere && premiere != year.Value))
            {
                decision.Selected = null;
                decision.Suggested = null;
                decision.Status = "review";
                decision.Reason = "provider_year_conflict";
                decision.SecondaryRuntimeMinutes = null;
                decision.ReviewEvidence.Add("An explicit original premiere date contradicts the folder year.");
            }

            if ((decision.Selected ?? decision.Suggested) is Movie accepted)
            {
                var laterEvents = decision.Candidates.Where(row => row.TmdbId > 0 &&
                    row.TmdbId == accepted.TmdbId && KnownYear(row.Year) &&
                    ReportedPremiereYear(row) is int eventYear && eventYear > row.Year)
                    .Select(row => ReportedPremiereYear(row).Value).Distinct().OrderBy(value => value);
                foreach (var eventYear in laterEvents)
                {
                    decision.ReviewEvidence.Add($"Provider premiere event year {eventYear} is later than the catalogue year; it is not treated as original-release evidence.");
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            decision.WikidataStatus = wikidataStatus;
            decision.WikidataRequests = wikiRequests;
            decision.TmdbEvidenceRequests = lookup.RequestCount;
            decision.LookupDurationMs = clock.ElapsedMilliseconds;
            if ((decision.Selected ?? decision.Suggested) is Movie translated &&
                !CanonicalWholeTitle(translated, WholeTitleKey(term)) &&
                translated.AlternateTitles?.Any(alias => alias.Types == "translation" && WholeTitleKey(alias.Title) == WholeTitleKey(term)) == true)
            {
                decision.ReviewEvidence.Add("Exact provider-supplied translated title corroborated by the matching checks.");
            }

            decision.ReviewEvidence.AddRange(lookup.DescribeLookups());
            decision.ReviewEvidence.Add($"Lookup diagnostics: {decision.LookupDurationMs} ms; TMDb evidence {lookup.RequestCount} requests; Wikidata {wikidataStatus}, {wikiRequests} network requests.");
            return decision;
        }

        private static MovieImportMatchDecision RecoverWikidataImdb(string term, int year, MovieMetadataPreferences preferences,
            IMovieImdbMetadataLookup imdb, MovieImportEvidenceLookup tmdb, Func<List<Movie>> manualLookup,
            WikidataMovieReview review, bool includeShortFilms, out string recoveredId)
        {
            recoveredId = null;
            if (review.Status != "ok" || review.Candidates.Count == 0 || review.Candidates.Count > 5)
            {
                return null;
            }

            var key = WholeTitleKey(term);
            var original = imdb.GetMovieIdentityCohort(term);
            bool ValidCohort(MovieImdbIdentityCohort cohort) => cohort != null && cohort.Complete &&
                cohort.Candidates != null && cohort.IndexedMovies > 0 && cohort.IndexedAliases >= 0 &&
                !string.IsNullOrWhiteSpace(cohort.GenerationId) &&
                cohort.Candidates.All(row => row != null && row.Tconst > 0 && IsMovieType(row.TitleType));
            if (!ValidCohort(original))
            {
                return null;
            }

            bool SameGeneration(MovieImdbIdentityCohort cohort) => ValidCohort(cohort) &&
                cohort.GenerationId == original.GenerationId && cohort.IndexedMovies == original.IndexedMovies &&
                cohort.IndexedAliases == original.IndexedAliases;
            (long, string, string, string, int, int) Fingerprint(ImdbTitleEntry row) =>
                (row.Tconst, row.TitleType, row.PrimaryTitle, row.OriginalTitle, row.StartYear, row.RuntimeMinutes);
            var details = new Dictionary<string, ImdbTitleEntry>(StringComparer.Ordinal);
            var exactDated = new List<ImdbTitleEntry>();
            foreach (var lead in review.Candidates)
            {
                if (lead.Statements == null || lead.Names == null || !lead.Names.Any(name => WholeTitleKey(name) == key))
                {
                    continue;
                }

                var ids = lead.Values("P345").Select(value => value.ToString()).Distinct().ToArray();
                if (ids.Length == 0)
                {
                    continue;
                }

                if (ids.Length != 1 || !Regex.IsMatch(ids[0], @"^tt[0-9]{7,10}$"))
                {
                    return null;
                }

                var id = ids[0];
                if (details.ContainsKey(id))
                {
                    continue;
                }

                var direct = imdb.GetTitle(id);
                if (direct == null || Id(direct) != id || !IsMovieType(direct.TitleType) || !KnownYear(direct.StartYear))
                {
                    return null;
                }

                details.Add(id, direct);
                if (direct.StartYear != year)
                {
                    continue;
                }

                var names = new[] { direct.PrimaryTitle, direct.OriginalTitle };
                if (!names.Any(name => WholeTitleKey(name) == key))
                {
                    var aliases = imdb.GetImportAlternateTitles(id);
                    if (aliases == null || aliases.Any(alias => alias == null) ||
                        !aliases.Any(alias => WholeTitleKey(alias.Title) == key))
                    {
                        // A same-year Wikidata lead without a real alias
                        // is not usable evidence; leave it for review.
                        return null;
                    }
                }

                if (!includeShortFilms && direct.RuntimeMinutes < 40)
                {
                    return null;
                }

                exactDated.Add(direct);
            }

            if (exactDated.Count != 1)
            {
                return null;
            }

            var target = exactDated[0];
            var alternateNames = new[] { target.PrimaryTitle, target.OriginalTitle }.Where(name =>
                !string.IsNullOrWhiteSpace(name) && name.Length <= 120 && !name.Any(char.IsControl) &&
                !string.Equals(name, term, StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (alternateNames.Count > 2)
            {
                return null;
            }

            var cohorts = new Dictionary<string, MovieImdbIdentityCohort>(StringComparer.OrdinalIgnoreCase) { [term] = original };
            foreach (var name in alternateNames)
            {
                var extra = imdb.GetMovieIdentityCohort(name);
                if (!SameGeneration(extra))
                {
                    return null;
                }

                cohorts.Add(name, extra);
            }

            var entries = cohorts.Values.SelectMany(cohort => cohort.Candidates).ToList();
            if (!entries.Any(row => Fingerprint(row) == Fingerprint(target)) ||
                details.Values.Any(detail => !entries.Any(row => Fingerprint(row) == Fingerprint(detail))) ||
                entries.GroupBy(Id).Any(group => group.Select(Fingerprint).Distinct().Count() != 1) ||
                entries.GroupBy(Id).Count() > MaxRivals ||
                entries.Any(row => Id(row) != Id(target) && (!KnownYear(row.StartYear) || row.StartYear == year)))
            {
                return null;
            }

            MovieImdbIdentityCohort ReadCombined(string requested)
            {
                if (!string.Equals(requested, term, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                foreach (var item in cohorts)
                {
                    var latest = imdb.GetMovieIdentityCohort(item.Key);
                    if (!SameGeneration(latest) ||
                        !latest.Candidates.Select(Fingerprint).OrderBy(row => row).SequenceEqual(
                            item.Value.Candidates.Select(Fingerprint).OrderBy(row => row)))
                    {
                        return null;
                    }
                }

                return new MovieImdbIdentityCohort
                {
                    Complete = true,
                    GenerationId = original.GenerationId,
                    IndexedMovies = original.IndexedMovies,
                    IndexedAliases = original.IndexedAliases,
                    Candidates = entries.GroupBy(Id).Select(group => group.First()).ToList()
                };
            }

            var recovered = EnforceFeaturePreference(Standalone(term, year, preferences, imdb, tmdb, manualLookup, includeShortFilms, ReadCombined), includeShortFilms);
            recoveredId = Id(target);
            return recovered;
        }

        // Extra BLUE-only policy. Keep the original catalogue metadata and
        // candidate list; verify actual direct premiere/title evidence before
        // preferring a production. A capped dated page is never complete.
        private static void TryOriginalEvidencePreview(string term, int year, MovieMetadataPreferences preferences,
            IMovieImdbMetadataLookup imdb, MovieImportEvidenceLookup tmdb, MovieImportMatchDecision decision, bool includeShortFilms)
        {
            var key = WholeTitleKey(term);
            bool Exact(Movie row) => Names(row).Any(name => WholeTitleKey(name) == key);
            bool Relevant(Movie row) => Exact(row) || LongerPlausibleTitle(term, row);
            bool Valid(Movie row) => row != null && row.TmdbId > 0 && !string.IsNullOrWhiteSpace(row.Title);
            bool Same(Movie a, Movie b) => (a.TmdbId > 0 && a.TmdbId == b.TmdbId) ||
                (Id(a.ImdbId) != null && Id(a.ImdbId) == Id(b.ImdbId));
            bool Possible(Movie row) => !KnownYear(row.Year) || Math.Abs(row.Year - year) <= 2 || PremiereYear(row) == year;

            // Do not issue optional searches for a genuine same-title
            // conflict that has no possible new premiere/original evidence.
            var visible = decision.Candidates.Where(row => Valid(row) && Exact(row)).ToList();
            var dateOpportunity = visible.Any(row => KnownYear(row.Year) && row.Year > year &&
                (Math.Abs(row.Year - year) <= 2 || PremiereYear(row) == year));
            var originalOpportunity = !includeShortFilms &&
                visible.Any(row => row.Year == year && IsFeature(row) && WholeTitleKey(row.OriginalTitle) == key) &&
                visible.Any(row => row.Year == year && IsFeature(row) &&
                    !string.IsNullOrWhiteSpace(row.OriginalTitle) && WholeTitleKey(row.OriginalTitle) != key);
            if (!dateOpportunity && !originalOpportunity)
            {
                return;
            }

            var broad = tmdb.SearchImportCandidates(term, null, SearchLimit);
            var dated = tmdb.SearchDatedImportCandidates(term, year, SearchLimit);
            if (broad == null || dated == null)
            {
                decision.Status = "failed";
                decision.Reason = "provider_unavailable";
                return;
            }

            if (dated.Count >= SearchLimit || broad.Any(row => !Valid(row)) || dated.Any(row => !Valid(row)))
            {
                return;
            }

            var observed = broad.Concat(dated).Concat(decision.Candidates.Where(Valid)).ToList();
            if (observed.GroupBy(row => row.TmdbId).Any(group =>
                    group.Select(row => (Id(row.ImdbId), row.Year)).Distinct().Count() != 1) ||
                observed.Where(row => Id(row.ImdbId) != null).GroupBy(row => Id(row.ImdbId))
                    .Any(group => group.Select(row => row.TmdbId).Distinct().Count() != 1))
            {
                decision.Reason = "provider_identity_conflict";
                return;
            }

            var targets = observed.Where(row => Relevant(row) && Possible(row))
                .GroupBy(row => row.TmdbId).ToList();
            if (targets.Count == 0 || targets.Count > 6)
            {
                return;
            }

            var details = new List<Movie>();
            foreach (var group in targets)
            {
                var detail = tmdb.GetByTmdbId(group.Key);
                if (!Valid(detail))
                {
                    return;
                }

                if (group.Any(row => row.TmdbId != detail.TmdbId ||
                    Id(row.ImdbId) != Id(detail.ImdbId) || row.Year != detail.Year ||
                    !string.Equals(row.Title, detail.Title, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(row.OriginalTitle) && WholeTitleKey(row.OriginalTitle) != WholeTitleKey(detail.OriginalTitle)) ||
                    (ReportedPremiereYear(row).HasValue && ReportedPremiereYear(detail).HasValue && ReportedPremiereYear(row) != ReportedPremiereYear(detail)) ||
                    (row.Runtime > 0 && detail.Runtime > 0 && IsFeature(row) != IsFeature(detail))))
                {
                    decision.Reason = "provider_identity_conflict";
                    return;
                }

                // Direct detail may add a name, never erase a relevant
                // candidate solely because a search result's alias is absent.
                if (!Relevant(detail) || (group.Any(Exact) && !Exact(detail)))
                {
                    return;
                }

                details.Add(MovieMetadataSearchService.MapTmdbTitle(detail));
            }

            // Unknown dates and runtimes are not negative evidence.
            // A directly corroborated known short remains outside the
            // feature-preview cohort even when its year is unknown.
            if (details.Any(row => !KnownYear(PremiereYear(row) ?? row.Year) &&
                (includeShortFilms || !IsKnownShort(row))))
            {
                return;
            }

            var sameYear = details.Where(row => (PremiereYear(row) ?? row.Year) == year &&
                (includeShortFilms || !IsKnownShort(row))).ToList();
            var exact = sameYear.Where(Exact).ToList();
            Movie lead = null;
            var originalPreference = false;
            if (exact.Count == 1)
            {
                lead = exact[0];
                if (lead.Year <= year || PremiereYear(lead) != year || sameYear.Any(row => !Same(row, lead)))
                {
                    return;
                }
            }
            else if (!includeShortFilms && exact.Count > 1 && exact.Count == sameYear.Count &&
                exact.All(row => IsFeature(row) && !string.IsNullOrWhiteSpace(row.OriginalTitle)))
            {
                var originals = exact.Where(row => WholeTitleKey(row.OriginalTitle) == key).ToList();
                if (originals.Count != 1 || exact.Any(row => row.Year != year) ||
                    exact.Select(row => WholeTitleKey(row.OriginalTitle)).Distinct().Count() != exact.Count)
                {
                    return;
                }

                lead = originals[0];
                // A different-year canonical title on a capped broad page
                // is not itself a contradiction of the explicit folder year.
                // The actual dated page, direct detail checks and distinct
                // original-title checks still govern this BLUE-only preview.
                originalPreference = true;
            }

            if (lead == null || (!includeShortFilms && !IsFeature(lead)) ||
                (!originalPreference && details.Any(row => !Same(row, lead) &&
                    !PremiereYear(row).HasValue && row.Year != year && Math.Abs(row.Year - year) <= 1 &&
                    (includeShortFilms || !IsKnownShort(row)))))
            {
                return;
            }

            // The real year-targeted page must contain the selected
            // production. For a different catalogue year also query that
            // exact year, without assigning it any matching confidence.
            if (lead.Year != year)
            {
                if (broad.Count >= SearchLimit)
                {
                    return;
                }

                var cataloguePage = tmdb.SearchDatedImportCandidates(term, lead.Year, SearchLimit);
                if (cataloguePage == null)
                {
                    decision.Status = "failed";
                    decision.Reason = "provider_unavailable";
                    return;
                }

                if (cataloguePage.Count >= SearchLimit || cataloguePage.Any(row => !Valid(row)) ||
                    !cataloguePage.Any(row => row.TmdbId == lead.TmdbId && Id(row.ImdbId) == Id(lead.ImdbId) &&
                        row.Year == lead.Year && Exact(row)) ||
                    cataloguePage.Any(row => Relevant(row) && Possible(row) && !details.Any(detail =>
                        Same(detail, row) && detail.Year == row.Year && Id(detail.ImdbId) == Id(row.ImdbId))))
                {
                    return;
                }
            }
            else if (!dated.Any(row => row.TmdbId == lead.TmdbId && Id(row.ImdbId) == Id(lead.ImdbId) && Exact(row)))
            {
                return;
            }

            var preview = lead;
            if (preferences.ImdbEnabled)
            {
                // Independently link all relevant productions against an
                // unchanged complete IMDb generation. No cross-manager data.
                var cohort = imdb.GetMovieIdentityCohort(term);
                if (cohort == null || !cohort.Complete || cohort.Candidates == null ||
                    cohort.IndexedMovies <= 0 || cohort.IndexedAliases < 0 || string.IsNullOrWhiteSpace(cohort.GenerationId) ||
                    cohort.Candidates.Any(entry => entry == null || entry.Tconst <= 0 || !IsMovieType(entry.TitleType)) ||
                    cohort.Candidates.GroupBy(Id).Any(group => group.Select(entry => (entry.StartYear, entry.OriginalTitle, entry.PrimaryTitle)).Distinct().Count() != 1))
                {
                    return;
                }

                var rows = cohort.Candidates.GroupBy(Id).Select(group => MovieMetadataSearchService.MapImdbTitle(group.First())).ToList();
                if (rows.Count(row => !KnownYear(row.Year) || Math.Abs(row.Year - year) <= 2) > MaxRivals)
                {
                    return;
                }

                foreach (var row in rows.Where(row => !KnownYear(row.Year) || Math.Abs(row.Year - year) <= 2))
                {
                    if (!Exact(row))
                    {
                        var aliases = imdb.GetImportAlternateTitles(row.ImdbId);
                        if (aliases == null || aliases.Any(alias => alias == null))
                        {
                            return;
                        }

                        row.AlternateTitles = aliases.Select(alias => new MovieAlternateTitle { Title = alias.Title, Ordering = alias.Ordering }).ToList();
                    }

                    if (Relevant(row) && (!KnownYear(row.Year) || !details.Any(detail => Id(detail.ImdbId) == Id(row.ImdbId) &&
                        (PremiereYear(detail) ?? detail.Year) == row.Year)))
                    {
                        return;
                    }
                }

                foreach (var detail in sameYear)
                {
                    var matches = rows.Where(row => Id(row.ImdbId) != null && Id(row.ImdbId) == Id(detail.ImdbId) &&
                        row.Year == year && Exact(row)).ToList();
                    if (matches.Count != 1 || (originalPreference &&
                        WholeTitleKey(matches[0].OriginalTitle) != WholeTitleKey(detail.OriginalTitle)))
                    {
                        return;
                    }

                    var linked = tmdb.GetUniqueImportIdentityByImdbId(matches[0].ImdbId);
                    if (linked == null || linked.TmdbId != detail.TmdbId || Id(linked.ImdbId) != Id(detail.ImdbId) ||
                        linked.Year != detail.Year || !Exact(linked) ||
                        (ReportedPremiereYear(linked).HasValue && ReportedPremiereYear(linked) != ReportedPremiereYear(detail)) ||
                        (!includeShortFilms && (!IsFeature(matches[0]) || !IsFeature(linked))))
                    {
                        return;
                    }
                }

                var final = imdb.GetMovieIdentityCohort(term);
                if (final == null || !final.Complete || final.Candidates == null ||
                    final.GenerationId != cohort.GenerationId || final.IndexedMovies != cohort.IndexedMovies ||
                    final.IndexedAliases != cohort.IndexedAliases || final.Candidates.Any(row => row == null) ||
                    !final.Candidates.Select(Id).OrderBy(id => id, StringComparer.Ordinal)
                        .SequenceEqual(cohort.Candidates.Select(Id).OrderBy(id => id, StringComparer.Ordinal)))
                {
                    return;
                }

                preview = Owned(rows.Single(row => Id(row.ImdbId) == Id(lead.ImdbId)), lead, preferences.PrimarySource);
            }

            decision.Candidates.Insert(0, preview);
            decision.Suggested = preview;
            decision.Reason = originalPreference ? "original_title_preview" : "original_premiere_preview";
            decision.ReviewEvidence.Add(originalPreference
                ? $"One exact original title matches the folder, while other feature candidates have distinct original titles: {DescribeEvidence(lead)}. Alternatives retained."
                : $"Direct provider original premiere year {year} matches the folder; catalogue year {lead.Year} is retained. {DescribeEvidence(lead)}.");
        }

        // Missing primary runtime is not a short film. This narrowly scoped
        // BLUE path begins ONLY with an independently confirmed production;
        // it does not rescue unresolved identity, aliases, rivals or a capped
        // page. Direct evidence from the configured secondary provider may
        // establish feature eligibility without writing over primary metadata.
        private static MovieImportMatchDecision ApplyFeaturePreference(MovieImportMatchDecision decision,
            string term, int? year, MovieMetadataPreferences preferences, IMovieImdbMetadataLookup imdb,
            MovieImportEvidenceLookup tmdb, bool includeShortFilms)
        {
            if (!includeShortFilms && preferences.ImdbEnabled && preferences.TmdbEnabled &&
                year.HasValue && decision.Status == "confirmed" && decision.Selected is Movie selected &&
                selected.Runtime <= 0 && selected.Year == year.Value && selected.TmdbId > 0 &&
                Id(selected.ImdbId) is string id)
            {
                try
                {
                    var key = WholeTitleKey(term);
                    var dated = tmdb.SearchDatedImportCandidates(term, year.Value, SearchLimit);
                    var primary = tmdb.GetByTmdbId(selected.TmdbId);
                    var independent = imdb.GetTitle(id);
                    if (dated == null)
                    {
                        throw new MovieImportEvidenceConflictException();
                    }

                    if (primary != null && independent != null &&
                        primary.TmdbId == selected.TmdbId && Id(primary.ImdbId) == id &&
                        independent.Tconst > 0 && Id(independent) == id && IsMovieType(independent.TitleType) &&
                        primary.Year == year.Value && independent.StartYear == year.Value &&
                        CanonicalWholeTitle(primary, key) &&
                        (WholeTitleKey(independent.PrimaryTitle) == key || WholeTitleKey(independent.OriginalTitle) == key) &&
                        (PremiereYear(primary) is not int premiere || premiere == year.Value) &&
                        dated.Count < SearchLimit && dated.All(row => row != null && row.TmdbId > 0) &&
                        dated.Any(row => row.TmdbId == selected.TmdbId && Id(row.ImdbId) == id &&
                            row.Year == year.Value && Names(row).Any(name => WholeTitleKey(name) == key)))
                    {
                        var independentRow = MovieMetadataSearchService.MapImdbTitle(independent);
                        var sameIdentity = decision.Candidates.Concat(dated).Append(primary).Append(independentRow)
                            .Where(row => row.TmdbId == selected.TmdbId || Id(row.ImdbId) == id).ToList();
                        var secondaryRuntime = preferences.PrimarySource == MovieMetadataSource.Tmdb
                            ? independent.RuntimeMinutes : primary.Runtime;
                        var primaryRuntime = preferences.PrimarySource == MovieMetadataSource.Tmdb
                            ? primary.Runtime : independent.RuntimeMinutes;
                        if (primaryRuntime <= 0 && secondaryRuntime >= 40 &&
                            sameIdentity.All(row => (row.TmdbId <= 0 || row.TmdbId == selected.TmdbId) &&
                                Id(row.ImdbId) == id && row.Year == year.Value &&
                                (PremiereYear(row) is not int observedPremiere || observedPremiere == year.Value) &&
                                (row.Runtime <= 0 || (row.Runtime >= 40 &&
                                    Math.Abs(row.Runtime - secondaryRuntime) <= Math.Max(5, secondaryRuntime / 10)))))
                        {
                            decision.Candidates.Add(MovieMetadataSearchService.MapTmdbTitle(primary));
                            decision.Candidates.Add(independentRow);
                            decision.Selected = null;
                            decision.Suggested = selected;
                            decision.Status = "review";
                            decision.Reason = "secondary_runtime_preview";
                            decision.SecondaryRuntimeMinutes = secondaryRuntime;
                            var source = preferences.PrimarySource == MovieMetadataSource.Tmdb ? "IMDb" : "TMDb";
                            decision.ReviewEvidence.Add($"Primary runtime is unknown. Direct {source} evidence for the same verified production reports {secondaryRuntime} minutes; primary metadata is unchanged.");
                        }
                    }
                }
                catch (MovieImportEvidenceConflictException)
                {
                    decision.Selected = null;
                    decision.Suggested = null;
                    decision.Status = "review";
                    decision.Reason = "provider_identity_conflict";
                }
                catch (Exception ex) when (ex is TmdbMetadataServiceException or ImdbMetadataServiceException)
                {
                    decision.Selected = null;
                    decision.Suggested = null;
                    decision.Status = "failed";
                    decision.Reason = "provider_unavailable";
                }
            }

            return EnforceFeaturePreference(decision, includeShortFilms);
        }

        private static MovieImportMatchDecision EnforceFeaturePreference(MovieImportMatchDecision decision, bool includeShortFilms)
        {
            if (!includeShortFilms && (decision.Selected ?? decision.Suggested) is Movie selected &&
                ((!IsFeature(selected) && !(decision.Reason == "secondary_runtime_preview" &&
                    decision.Status == "review" && decision.SecondaryRuntimeMinutes >= 40 && selected.Runtime <= 0)) ||
                 decision.Candidates.Any(row => IsKnownShort(row) &&
                    ((selected.TmdbId > 0 && row.TmdbId == selected.TmdbId) ||
                     (Id(selected.ImdbId) != null && Id(row.ImdbId) == Id(selected.ImdbId))))))
            {
                decision.ReviewEvidence.Add($"Feature-length requirement not satisfied for {DescribeEvidence(selected)}.");
                decision.Selected = null;
                decision.Suggested = null;
                decision.Status = "review";
                decision.Reason = "feature_length_required";
                decision.SecondaryRuntimeMinutes = null;
            }

            return decision;
        }

        private static bool CorroboratesFeatureEpisode(Movie row, ImdbTitleEntry direct, string key, int year)
        {
            return row != null && row.TmdbId > 0 && direct != null && direct.Tconst > 0 &&
                !string.IsNullOrWhiteSpace(key) && KnownYear(year) && direct.TitleType == "tvEpisode" && Id(direct) == Id(row.ImdbId) &&
                direct.StartYear == year && row.Year == year && IsFeature(row) && direct.RuntimeMinutes >= 40 &&
                Math.Abs(row.Runtime - direct.RuntimeMinutes) <= Math.Max(5, direct.RuntimeMinutes / 10) &&
                CanonicalWholeTitle(row, key) &&
                (WholeTitleKey(direct.PrimaryTitle) == key || WholeTitleKey(direct.OriginalTitle) == key);
        }

        internal static bool CorroboratesFeatureEpisode(Movie row, ImdbTitleEntry direct)
        {
            return direct != null &&
                (CorroboratesFeatureEpisode(row, direct, WholeTitleKey(direct.PrimaryTitle), direct.StartYear) ||
                 CorroboratesFeatureEpisode(row, direct, WholeTitleKey(direct.OriginalTitle), direct.StartYear)) &&
                (PremiereYear(row) is not int premiere || premiere == direct.StartYear);
        }

        // A TV episode in IMDb can be a standalone feature in the TMDb
        // catalogue. Verify the unique direct Movie link and dated evidence;
        // differing classification can never establish a GREEN verdict.
        private static void TryFeatureEpisodePreview(string term, int year, MovieMetadataPreferences preferences,
            IMovieImdbMetadataLookup imdb, ITmdbMovieMetadataLookup tmdb, MovieImportMatchDecision decision,
            List<Movie> raw, List<ImdbTitleEntry> entries, Dictionary<string, MovieImdbIdentityCohort> terms,
            List<(Movie Movie, ImdbTitleEntry Episode)> episodes, bool includeShortFilms)
        {
            decision.Reason = "competing_identities";
            var key = WholeTitleKey(term);
            if (episodes.Count != 1)
            {
                return;
            }

            var (lead, episode) = episodes[0];
            bool Same(Movie row) => row.TmdbId == lead.TmdbId && Id(row.ImdbId) == Id(lead.ImdbId);
            bool Rival(Movie row) => !Same(row) &&
                Names(row).Any(name => WholeTitleKey(name) == key) &&
                (includeShortFilms || !IsKnownShort(row)) &&
                (row.Year == year || (!KnownYear(row.Year) && row.Runtime > 0));
            var dated = tmdb.SearchDatedImportCandidates(term, year, SearchLimit);
            if (dated == null)
            {
                decision.Status = "failed";
                decision.Reason = "provider_unavailable";
                return;
            }

            if (dated.Count >= SearchLimit || dated.Any(row => row == null || row.TmdbId <= 0))
            {
                decision.Reason = "incomplete_candidate_page";
                return;
            }

            var all = raw.Concat(dated).ToList();
            decision.Candidates.AddRange(dated.Select(MovieMetadataSearchService.MapTmdbTitle));
            if (all.GroupBy(row => row.TmdbId).Any(group => group.Select(row => (Id(row.ImdbId), row.Year)).Distinct().Count() != 1) ||
                all.Where(row => Id(row.ImdbId) != null).GroupBy(row => Id(row.ImdbId)).Any(group => group.Select(row => row.TmdbId).Distinct().Count() != 1))
            {
                decision.Reason = "provider_identity_conflict";
                return;
            }

            if (!dated.Any(row => Same(row) && CorroboratesFeatureEpisode(row, episode, key, year)) ||
                all.Any(Rival) || dated.Any(row => !Same(row) && !KnownYear(row.Year) &&
                    Names(row).Any(name => WholeTitleKey(name) == key) && (includeShortFilms || !IsKnownShort(row))))
            {
                return;
            }

            // Inspect the real IMDb cohort, including aliases. A dated
            // competing feature or an undated feature with positive runtime
            // is not weak evidence. Undated unknown-runtime records remain
            // unresolved evidence, not excluded identities.
            foreach (var entry in entries.GroupBy(Id).Select(group => group.First()))
            {
                if (entry.StartYear == year || !KnownYear(entry.StartYear))
                {
                    if (!includeShortFilms && entry.RuntimeMinutes is > 0 and < 40)
                    {
                        continue;
                    }

                    if (entry.StartYear == year || entry.RuntimeMinutes > 0)
                    {
                        return;
                    }
                }
            }

            var detail = tmdb.GetByTmdbId(lead.TmdbId);
            var linked = tmdb.GetUniqueImportIdentityByImdbId(lead.ImdbId);
            if (detail == null || linked == null || !Same(detail) || !Same(linked) ||
                !CorroboratesFeatureEpisode(detail, episode, key, year) ||
                !CorroboratesFeatureEpisode(linked, episode, key, year) ||
                new[] { lead, detail, linked }.Any(row => PremiereYear(row) is int premiere && premiere != year))
            {
                decision.Reason = "provider_identity_conflict";
                return;
            }

            foreach (var pair in terms)
            {
                var final = imdb.GetMovieIdentityCohort(pair.Key);
                if (final == null || !final.Complete || final.Candidates == null ||
                    final.GenerationId != pair.Value.GenerationId || final.IndexedMovies != pair.Value.IndexedMovies ||
                    final.IndexedAliases != pair.Value.IndexedAliases || final.Candidates.Any(row => row == null) ||
                    !final.Candidates.Select(Id).OrderBy(id => id, StringComparer.Ordinal)
                        .SequenceEqual(pair.Value.Candidates.Select(Id).OrderBy(id => id, StringComparer.Ordinal)))
                {
                    decision.Reason = "incomplete_candidate_page";
                    return;
                }
            }

            var preview = Owned(MovieMetadataSearchService.MapImdbTitle(episode), MovieMetadataSearchService.MapTmdbTitle(detail), preferences.PrimarySource);
            decision.Candidates.Insert(0, preview);
            decision.Suggested = preview;
            decision.Reason = "feature_episode_preview";
            decision.ReviewEvidence.Add($"TMDb Movie {lead.TmdbId} and IMDb {Id(episode)} agree on exact title, year and feature-length runtime; IMDb classifies it as a TV episode. This is a suggestion only.");
            decision.ReviewEvidence.AddRange(all.Where(row => !Same(row) && !KnownYear(row.Year) && row.Runtime <= 0 &&
                Names(row).Any(name => WholeTitleKey(name) == key)).GroupBy(row => row.TmdbId).Take(6)
                .Select(group => $"Unresolved undated rival without runtime: {DescribeEvidence(group.First())}."));
        }

        private static MovieImportMatchDecision DecideCore(string term, int? year, MovieMetadataPreferences preferences,
            IMovieImdbMetadataLookup imdb, ITmdbMovieMetadataLookup tmdb, Func<List<Movie>> manualLookup, bool includeShortFilms)
        {
            var decision = new MovieImportMatchDecision();
            MovieImportMatchDecision Hold(string reason, string status = "review")
            {
                decision.Reason = reason;
                decision.Status = status;
                decision.Selected = null;
                decision.Suggested = null;
                return decision;
            }

            if (string.IsNullOrWhiteSpace(term) || term.Length > 120 || term.Any(char.IsControl) ||
                Key(term).Length == 0 || (year.HasValue && !KnownYear(year.Value)))
            {
                return Hold("invalid_physical_evidence");
            }

            try
            {
                if (!preferences.ImdbEnabled || !preferences.TmdbEnabled)
                {
                    return Standalone(term, year, preferences, imdb, tmdb, manualLookup, includeShortFilms);
                }

                var cohort = imdb.GetMovieIdentityCohort(term);
                if (cohort == null || !cohort.Complete || cohort.Candidates == null ||
                    cohort.IndexedMovies <= 0 || cohort.IndexedAliases < 0 ||
                    string.IsNullOrWhiteSpace(cohort.GenerationId))
                {
                    decision.Candidates = manualLookup() ?? new List<Movie>();
                    decision.ReviewEvidence.Add("IMDb identity cohort is unavailable or does not report a complete index generation.");
                    return Hold("incomplete_candidate_page");
                }

                // Start with the actual physical title/year, then retain the
                // broad page for unknown-year and contradictory identities.
                // As in Series, assess all observed evidence before deciding,
                // not only the initially ranked page. The two provider page
                // limits are independent; never treat their union as a page.
                var initialDated = year.HasValue
                    ? tmdb.SearchDatedImportCandidates(term, year.Value, SearchLimit)
                    : new List<Movie>();
                if (initialDated == null)
                {
                    return Hold("provider_unavailable", "failed");
                }

                var raw = tmdb.SearchImportCandidates(term, null, SearchLimit);
                if (raw == null)
                {
                    return Hold("provider_unavailable", "failed");
                }

                var observed = initialDated.Concat(raw).ToList();
                var tv = observed.Where(row => row != null && row.TmdbId > 0).ToList();
                decision.Candidates.AddRange(tv.Select(MovieMetadataSearchService.MapTmdbTitle));
                if (tv.Count != observed.Count || initialDated.Count >= SearchLimit)
                {
                    if (tv.Count != observed.Count)
                    {
                        decision.ReviewEvidence.Add($"TMDb returned {observed.Count - tv.Count} invalid candidate rows.");
                    }

                    if (initialDated.Count >= SearchLimit)
                    {
                        decision.ReviewEvidence.Add($"The year-targeted TMDb response reached its {SearchLimit}-result limit; additional productions may be missing.");
                    }

                    return Hold("incomplete_candidate_page");
                }

                // Do not let a later ranked result overwrite a contradictory
                // identity/date from the other query. Keep raw observations.
                if (tv.GroupBy(row => row.TmdbId).Any(group =>
                        group.Select(row => (Id(row.ImdbId), row.Year, WholeTitleKey(row.Title))).Distinct().Count() != 1 ||
                        group.Select(row => WholeTitleKey(row.OriginalTitle)).Where(name => name.Length > 0).Distinct().Count() > 1 ||
                        group.Select(PremiereYear).Where(date => date.HasValue).Distinct().Count() > 1 ||
                        (!includeShortFilms && group.Select(row => row.Runtime).Where(runtime => runtime > 0)
                            .Select(runtime => runtime >= 40).Distinct().Count() > 1)) ||
                    tv.Where(row => Id(row.ImdbId) != null).GroupBy(row => Id(row.ImdbId))
                        .Any(group => group.Select(row => row.TmdbId).Distinct().Count() != 1))
                {
                    return Hold("provider_identity_conflict");
                }

                var terms = new Dictionary<string, MovieImdbIdentityCohort>(StringComparer.OrdinalIgnoreCase)
                {
                    [term] = cohort
                };
                bool SameGeneration(MovieImdbIdentityCohort other) =>
                    other != null && other.Complete && other.Candidates != null &&
                    other.GenerationId == cohort.GenerationId &&
                    other.IndexedMovies == cohort.IndexedMovies &&
                    other.IndexedAliases == cohort.IndexedAliases;
                var entries = cohort.Candidates.ToList();
                var exactKey = WholeTitleKey(term);
                var bridgeUnresolved = false;
                var episodes = new List<(Movie Movie, ImdbTitleEntry Episode)>();
                foreach (var row in tv.Where(row =>
                    Id(row.ImdbId) != null &&
                    Names(row).Any(name => WholeTitleKey(name) == exactKey) &&
                    (!year.HasValue || !KnownYear(row.Year) || Math.Abs(row.Year - year.Value) <= 2)))
                {
                    if (entries.Any(entry => entry != null && Id(entry) == Id(row.ImdbId)))
                    {
                        continue;
                    }

                    // A provider's real official alias is an observed name,
                    // not a guessed spelling. Query the other provider's
                    // actual primary/original title cohort to recover the ID.
                    var recovered = false;
                    foreach (var name in new[] { row.Title, row.OriginalTitle }.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        if (!terms.TryGetValue(name, out var extra))
                        {
                            if (terms.Count >= MaxBridgeTerms)
                            {
                                break;
                            }

                            extra = imdb.GetMovieIdentityCohort(name);
                            if (!SameGeneration(extra))
                            {
                                return Hold("incomplete_candidate_page");
                            }

                            terms.Add(name, extra);
                            entries.AddRange(extra.Candidates);
                        }

                        if (extra.Candidates.Any(entry => entry != null && Id(entry) == Id(row.ImdbId)))
                        {
                            recovered = true;
                            break;
                        }
                    }

                    if (!recovered && year.HasValue && row.Year == year.Value)
                    {
                        var direct = imdb.GetTitle(Id(row.ImdbId));
                        if (direct != null && (Id(direct) != Id(row.ImdbId) || !IsMovieType(direct.TitleType)))
                        {
                            if (!CorroboratesFeatureEpisode(row, direct, WholeTitleKey(term), year.Value))
                            {
                                decision.ReviewEvidence.Add($"IMDb direct identity {Id(row.ImdbId)} reports title type {direct.TitleType}; matching feature evidence is insufficient.");
                                return Hold("provider_identity_conflict");
                            }

                            if (episodes.All(item => item.Movie.TmdbId != row.TmdbId))
                            {
                                episodes.Add((row, direct));
                            }
                        }
                    }

                    bridgeUnresolved |= !recovered;
                }

                if (entries.Any(row => row == null || row.Tconst <= 0 || !IsMovieType(row.TitleType)) ||
                    entries.GroupBy(Id).Any(group => group.Select(row => (row.StartYear, row.PrimaryTitle, row.OriginalTitle, row.TitleType)).Distinct().Count() != 1) ||
                    tv.GroupBy(row => row.TmdbId).Any(group => group.Select(row => (Id(row.ImdbId), row.Year)).Distinct().Count() != 1) ||
                    tv.Where(row => Id(row.ImdbId) != null).GroupBy(row => Id(row.ImdbId)).Any(group => group.Select(row => row.TmdbId).Distinct().Count() != 1))
                {
                    return Hold("provider_identity_conflict");
                }

                if (episodes.Count > 0)
                {
                    decision.Candidates.AddRange(entries.GroupBy(Id).Select(group => MovieMetadataSearchService.MapImdbTitle(group.First())));
                    TryFeatureEpisodePreview(term, year.Value, preferences, imdb, tmdb, decision, tv, entries, terms, episodes, includeShortFilms);
                    return decision;
                }

                var indexed = entries.GroupBy(Id).Select(group => group.First()).ToList();
                var imdbRows = indexed.Select(MovieMetadataSearchService.MapImdbTitle).ToList();
                decision.Candidates.AddRange(imdbRows);
                var key = WholeTitleKey(term);
                var rivalKeys = terms.Keys.Select(RivalKey).ToHashSet(StringComparer.Ordinal);
                bool Comparable(Movie row) => Names(row).Any(name => rivalKeys.Contains(RivalKey(name)));
                bool Exact(Movie row) => Names(row).Any(name => WholeTitleKey(name) == key);
                bool Distant(int date) => year.HasValue && KnownYear(date) && Math.Abs(date - year.Value) > 2;
                bool DistantRecord(Movie row) => Distant(row.Year) &&
                    (PremiereYear(row) is not int premiere ||
                        (Distant(premiere) && Math.Sign(premiere - year.Value) == Math.Sign(row.Year - year.Value)));
                var plausible = imdbRows.Where(row => !DistantRecord(row) ||
                    tv.Any(candidate => Id(candidate.ImdbId) == Id(row.ImdbId) &&
                        (!DistantRecord(candidate) || candidate.Year != row.Year))).ToList();

                if (plausible.Count > MaxRivals)
                {
                    return Hold("competing_identities");
                }

                var confirmed = new List<(Movie Imdb, Movie Tmdb)>();
                var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var unresolved = new List<string>();
                void Note(string message, Movie candidate)
                {
                    if (decision.ReviewEvidence.Count < 12)
                    {
                        decision.ReviewEvidence.Add($"{message}: {DescribeEvidence(candidate)}.");
                    }
                }

                if (bridgeUnresolved)
                {
                    unresolved.Add("additional_identity_unverified");
                }

                foreach (var row in imdbRows.Where(row => !plausible.Contains(row)))
                {
                    // Actual indexed distant year, with no contrary visible
                    // provider date; absence from TMDb is NOT the proof.
                    excluded.Add(row.ImdbId);
                }

                foreach (var candidate in plausible)
                {
                    if (!Exact(candidate))
                    {
                        var aliases = imdb.GetImportAlternateTitles(candidate.ImdbId);
                        if (aliases == null || aliases.Any(alias => alias == null))
                        {
                            unresolved.Add("independent_identity_unverified");
                            Note("IMDb alternative-title lookup incomplete", candidate);
                            continue;
                        }

                        candidate.AlternateTitles = aliases.Where(alias => !string.IsNullOrWhiteSpace(alias.Title))
                            .Select(alias => new MovieAlternateTitle { Title = alias.Title, Ordering = alias.Ordering }).ToList();
                    }

                    // A cohort member may be linked solely through an
                    // official alias. A missing alias response is not proof
                    // of irrelevance, so keep it as a live rival.
                    if (!Comparable(candidate))
                    {
                        if (Names(candidate).Any(name => WithoutArticle(name) == WithoutArticle(term) &&
                                WholeTitleKey(name) != WholeTitleKey(term)) &&
                            !tv.Any(row => Id(row.ImdbId) == Id(candidate.ImdbId) && Exact(row)))
                        {
                            excluded.Add(candidate.ImdbId);
                            Note("Distinct leading article; no exact official title or alias found", candidate);
                            continue;
                        }

                        unresolved.Add("independent_identity_unverified");
                        Note("IMDb cohort member has no corroborated comparable official title", candidate);
                        continue;
                    }

                    var linked = tmdb.GetUniqueImportIdentityByImdbId(candidate.ImdbId);
                    if (linked == null || linked.TmdbId <= 0 || Id(linked.ImdbId) != Id(candidate.ImdbId))
                    {
                        unresolved.Add(KnownYear(candidate.Year) ? "independent_identity_unverified" : "unknown_year_identity_conflict");
                        Note("No unique matching TMDb identity returned for IMDb candidate", candidate);
                        continue;
                    }

                    if (tv.Any(row =>
                        (row.TmdbId == linked.TmdbId && Id(row.ImdbId) != Id(candidate.ImdbId)) ||
                        (Id(row.ImdbId) == Id(candidate.ImdbId) &&
                         (row.TmdbId != linked.TmdbId || row.Year != linked.Year))))
                    {
                        return Hold("provider_identity_conflict");
                    }

                    var tmdbRow = MovieMetadataSearchService.MapTmdbTitle(linked);
                    decision.Candidates.Add(tmdbRow);
                    var commonName = Names(candidate).Select(WholeTitleKey).Where(name => name.Length > 0).Intersect(Names(tmdbRow).Select(WholeTitleKey), StringComparer.Ordinal).Any();
                    if (!commonName)
                    {
                        // Try actual IMDb AKAs for translated names. Do not
                        // construct an alias from the folder or ranking.
                        var aliases = imdb.GetImportAlternateTitles(candidate.ImdbId);
                        if (aliases == null || aliases.Any(alias => alias == null))
                        {
                            unresolved.Add("independent_identity_unverified");
                            Note("IMDb alternative-title lookup incomplete", candidate);
                            continue;
                        }

                        candidate.AlternateTitles = aliases.Where(alias => !string.IsNullOrWhiteSpace(alias.Title))
                            .Select(alias => new MovieAlternateTitle { Title = alias.Title, Ordering = alias.Ordering }).ToList();
                        commonName = Names(candidate).Select(WholeTitleKey).Where(name => name.Length > 0).Intersect(Names(tmdbRow).Select(WholeTitleKey), StringComparer.Ordinal).Any();
                    }

                    if (!commonName)
                    {
                        unresolved.Add("independent_identity_unverified");
                        Note("Linked IMDb and TMDb records have no shared official title", candidate);
                        continue;
                    }

                    // A genuinely distant linked production may have
                    // different provider years. As in Series, require all
                    // known original-date evidence to be on the same side
                    // and corroborate the direct primary identity.
                    if (year.HasValue && candidate.Year != tmdbRow.Year &&
                        IsDistantDatedRival(year.Value, candidate, tmdbRow, tv))
                    {
                        var detail = tmdb.GetByTmdbId(tmdbRow.TmdbId);
                        if (detail != null && IsDistantDatedRival(year.Value, candidate, tmdbRow, tv.Append(detail)))
                        {
                            // Keep both original provider records and dates;
                            // this is exclusion, not a year reconciliation.
                            decision.Candidates.Add(MovieMetadataSearchService.MapTmdbTitle(detail));
                            excluded.Add(candidate.ImdbId);
                            Note("Linked rival has independently corroborated distant dates", candidate);
                            continue;
                        }

                        if (detail != null)
                        {
                            decision.Candidates.Add(MovieMetadataSearchService.MapTmdbTitle(detail));
                            Note("Direct detail contradicts distant rival evidence", detail);
                            return Hold("provider_identity_conflict");
                        }
                    }

                    // Positive, same-ID date proof can exclude an undated
                    // rival or a different production with coherent dates.
                    if (year.HasValue &&
                        ((DistantRecord(tmdbRow) && !KnownYear(candidate.Year)) ||
                         (KnownYear(candidate.Year) && candidate.Year == tmdbRow.Year && candidate.Year != year.Value)) &&
                        (PremiereYear(tmdbRow) is not int rivalPremiere || rivalPremiere == tmdbRow.Year) &&
                        !tv.Any(row => row.TmdbId == tmdbRow.TmdbId && PremiereYear(row) is int observedPremiere &&
                            observedPremiere != tmdbRow.Year))
                    {
                        excluded.Add(candidate.ImdbId);
                        continue;
                    }

                    if (!KnownYear(candidate.Year) && !KnownYear(tmdbRow.Year))
                    {
                        unresolved.Add("unknown_year_identity_conflict");
                        Note("Both linked providers lack a known year", candidate);
                        continue;
                    }

                    if (KnownYear(candidate.Year) && KnownYear(tmdbRow.Year) &&
                        Math.Abs(candidate.Year - tmdbRow.Year) > 2)
                    {
                        unresolved.Add("provider_year_conflict");
                        Note($"IMDb year {candidate.Year} and TMDb year {tmdbRow.Year}; folder year {year?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}", candidate);
                        continue;
                    }

                    if (year.HasValue && candidate.Year != year.Value && tmdbRow.Year != year.Value)
                    {
                        unresolved.Add("provider_year_conflict");
                        Note($"IMDb year {candidate.Year} and TMDb year {tmdbRow.Year}; folder year {year?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}", candidate);
                        continue;
                    }

                    // A catalogue/theatrical year is not an alternative
                    // premiere year. Keep mismatched provider years out of
                    // GREEN; the explicit premiere-evidence preview is separate.
                    if ((KnownYear(candidate.Year) && KnownYear(tmdbRow.Year) && candidate.Year != tmdbRow.Year) ||
                        (year.HasValue && PremiereYear(tmdbRow) is int premiere && premiere != year.Value))
                    {
                        unresolved.Add("provider_year_conflict");
                        Note($"Original release evidence requires reconciliation (IMDb {candidate.Year}, TMDb {tmdbRow.Year}, explicit premiere {PremiereYear(tmdbRow)?.ToString(CultureInfo.InvariantCulture) ?? "unknown"})", candidate);
                        continue;
                    }

                    // Require an actual provider exact name, including articles.
                    if (!Exact(candidate) && !Exact(tmdbRow))
                    {
                        unresolved.Add("title_mismatch");
                        Note("Linked records do not have an exact official title for this folder", candidate);
                        continue;
                    }

                    confirmed.Add((candidate, tmdbRow));
                }

                // Do not silently exclude TMDb-only comparable identities.
                // A record absent from the IMDb cohort is still a rival
                // unless its actual known date positively excludes it.
                foreach (var row in tv.Where(Comparable))
                {
                    var id = Id(row.ImdbId);
                    if (confirmed.Any(pair => pair.Tmdb.TmdbId == row.TmdbId && Id(pair.Imdb.ImdbId) == id))
                    {
                        continue;
                    }

                    if ((id != null && excluded.Contains(id) && year.HasValue && KnownYear(row.Year) && row.Year != year.Value) ||
                        (DistantRecord(row) &&
                         !imdbRows.Any(candidate => Id(candidate.ImdbId) == id && !DistantRecord(candidate))))
                    {
                        continue;
                    }

                    unresolved.Add("additional_identity_unverified");
                    Note("TMDb candidate not independently resolved", row);
                }

                // A separate, primary-owned preview is allowed only after
                // the independent verification path has completed its
                // contradiction checks. It cannot manufacture a green match.
                MovieImportMatchDecision PreviewOrHold(string reason)
                {
                    var held = Hold(reason);
                    if (!year.HasValue || reason is not ("unknown_year_identity_conflict" or
                        "competing_identities" or "independent_identity_unverified" or
                        "additional_identity_unverified" or "provider_year_conflict" or
                        "requires_manual_review"))
                    {
                        return held;
                    }

                    var wholeKey = WholeTitleKey(term);
                    bool WholeExact(Movie row) => Names(row).Any(name => WholeTitleKey(name) == wholeKey);
                    if (decision.Candidates.Where(row => row.TmdbId > 0 && row.Year == year.Value && WholeExact(row) &&
                        (includeShortFilms || !IsKnownShort(row)))
                        .Select(row => row.TmdbId).Distinct().Take(2).Count() > 1)
                    {
                        return held;
                    }

                    var dated = tmdb.SearchDatedImportCandidates(term, year.Value, SearchLimit);
                    if (dated == null)
                    {
                        return Hold("provider_unavailable", "failed");
                    }

                    if (dated.Any(row => row == null || row.TmdbId <= 0))
                    {
                        return Hold("incomplete_candidate_page");
                    }

                    var primary = decision.Candidates.Where(row => row.TmdbId > 0)
                        .Concat(dated.Select(MovieMetadataSearchService.MapTmdbTitle)).ToList();
                    decision.Candidates.AddRange(dated.Select(MovieMetadataSearchService.MapTmdbTitle));
                    if (primary.GroupBy(row => row.TmdbId).Any(group =>
                            group.Select(row => (Id(row.ImdbId), row.Year)).Distinct().Count() != 1) ||
                        primary.Where(row => Id(row.ImdbId) != null).GroupBy(row => Id(row.ImdbId)).Any(group =>
                            group.Select(row => row.TmdbId).Distinct().Count() != 1))
                    {
                        return Hold("provider_identity_conflict");
                    }

                    if (dated.Count >= SearchLimit)
                    {
                        decision.ReviewEvidence.Add($"The year-targeted TMDb response reached its {SearchLimit}-result limit; additional productions may be missing.");
                        return Hold("incomplete_candidate_page");
                    }

                    // Hydrate real same-year aliases before deciding that a
                    // differently worded IMDb result is not an exact rival.
                    foreach (var row in imdbRows.Where(row => row.Year == year.Value && !WholeExact(row)))
                    {
                        var aliases = imdb.GetImportAlternateTitles(row.ImdbId);
                        if (aliases == null || aliases.Any(alias => alias == null))
                        {
                            return held;
                        }

                        row.AlternateTitles = aliases.Select(alias => new MovieAlternateTitle
                        {
                            Title = alias.Title,
                            Ordering = alias.Ordering
                        }).ToList();
                    }

                    var exact = primary.Where(row => row.Year == year.Value && WholeExact(row) &&
                        (includeShortFilms || !IsKnownShort(row)))
                        .GroupBy(row => row.TmdbId).ToList();
                    if (exact.Count != 1)
                    {
                        return held;
                    }

                    var lead = exact[0].First();
                    var id = Id(lead.ImdbId);
                    var indexedLead = imdbRows.SingleOrDefault(row => id != null && Id(row.ImdbId) == id);
                    if (id != null && indexedLead == null)
                    {
                        var direct = imdb.GetTitle(id);
                        if (direct != null && (Id(direct) != id || !IsMovieType(direct.TitleType)))
                        {
                            decision.ReviewEvidence.Add($"IMDb direct identity {id} reports title type {direct.TitleType}; the TMDb Movie link conflicts.");
                            return Hold("provider_identity_conflict");
                        }
                    }

                    bool SameIdentity(Movie row) => (row.TmdbId > 0 && row.TmdbId == lead.TmdbId) ||
                        (id != null && Id(row.ImdbId) == id);

                    // A comparable same-year production is a veto unless
                    // its actual complete title is different and the two
                    // known runtimes support that distinction. Never use a
                    // short runtime alone to exclude an exact-title rival.
                    bool WeakerRuntime(Movie row) => includeShortFilms ? MateriallyShorter(row.Runtime, lead.Runtime) : IsKnownShort(row);
                    bool CredibleRival(Movie row) => !SameIdentity(row) &&
                        (includeShortFilms || !IsKnownShort(row)) &&
                        ((row.Year == year.Value && (WholeExact(row) ||
                            ((Comparable(row) || (LongerPlausibleTitle(term, row) &&
                             (!CanonicalWholeTitle(lead, wholeKey) || !IsFeature(lead)))) &&
                             !WeakerRuntime(row)))) ||
                         (KnownYear(row.Year) && !DistantRecord(row) && row.Year != year.Value &&
                          WholeExact(row) && !excluded.Contains(row.ImdbId)) ||
                         (!DistantRecord(row) && LongerPlausibleTitle(term, row) &&
                          (!CanonicalWholeTitle(lead, wholeKey) || !IsFeature(lead)) && !WeakerRuntime(row)) ||
                         (!KnownYear(row.Year) && WholeExact(row) && row.TmdbId > 0 &&
                          !WeakerRuntime(row) &&
                          (row.Runtime > 0 || Id(row.ImdbId) != null)));

                    if (!dated.Any(row => row.TmdbId == lead.TmdbId && row.Year == year.Value && WholeExact(row)) ||
                        (indexedLead != null && KnownYear(indexedLead.Year) && indexedLead.Year != year.Value) ||
                        primary.Any(CredibleRival) || imdbRows.Any(CredibleRival) ||
                        HasAdjacentCanonicalRival(lead, primary, wholeKey))
                    {
                        return held;
                    }

                    // Do not resolve shortened chapter/alias conflicts by
                    // taking the first ranked production.
                    if (!CanonicalWholeTitle(lead, wholeKey) && primary.Any(row =>
                        !SameIdentity(row) && !DistantRecord(row) &&
                        (LongerPlausibleTitle(term, row) || LongerPlausibleTitle(row.Title, lead))))
                    {
                        return held;
                    }

                    var detail = tmdb.GetByTmdbId(lead.TmdbId);
                    if (detail == null)
                    {
                        return held;
                    }

                    if (detail.TmdbId != lead.TmdbId || detail.Year != lead.Year ||
                        Id(detail.ImdbId) != id || !WholeExact(detail))
                    {
                        return Hold("provider_identity_conflict");
                    }

                    if (PremiereYear(detail) is int premiere && premiere != year.Value)
                    {
                        return Hold("provider_year_conflict");
                    }

                    if (!includeShortFilms && (!IsFeature(lead) || !IsFeature(detail)))
                    {
                        return Hold("feature_length_required");
                    }

                    foreach (var item in terms)
                    {
                        var final = imdb.GetMovieIdentityCohort(item.Key);
                        if (!SameGeneration(final) || final.Candidates.Any(entry => entry == null) ||
                            !final.Candidates.Select(Id).OrderBy(value => value, StringComparer.Ordinal)
                                .SequenceEqual(item.Value.Candidates.Select(Id).OrderBy(value => value, StringComparer.Ordinal)))
                        {
                            return Hold("incomplete_candidate_page");
                        }
                    }

                    var preview = lead;
                    if (preferences.PrimarySource == MovieMetadataSource.Imdb)
                    {
                        if (indexedLead == null || indexedLead.Year != year.Value || !WholeExact(indexedLead))
                        {
                            return held;
                        }

                        preview = Owned(indexedLead, lead, preferences.PrimarySource);
                    }

                    decision.Candidates.Insert(0, preview);
                    decision.Suggested = preview;
                    decision.Reason = "credible_primary_preview";
                    return decision;
                }

                // This opt-out changes preview eligibility, not canonical
                // verification. All original rival evidence remains visible.
                // Unknown runtimes and inconsistent linked runtimes are vetoes.
                if (!includeShortFilms && year.HasValue && !bridgeUnresolved)
                {
                    var wholeKey = WholeTitleKey(term);
                    bool WholeExact(Movie row) => Names(row).Any(name => WholeTitleKey(name) == wholeKey);
                    var features = confirmed.Where(pair => IsFeature(pair.Imdb) && IsFeature(pair.Tmdb) &&
                        CorroboratedRuntime(pair.Imdb, pair.Tmdb) && pair.Imdb.Year == year.Value &&
                        pair.Tmdb.Year == year.Value && WholeExact(pair.Imdb) && WholeExact(pair.Tmdb)).ToList();
                    if (features.Count == 1)
                    {
                        var feature = features[0];
                        bool SameIdentity(Movie row) => (row.TmdbId > 0 && row.TmdbId == feature.Tmdb.TmdbId) ||
                            Id(row.ImdbId) == Id(feature.Imdb.ImdbId);
                        bool Relevant(Movie row) => !SameIdentity(row) &&
                            (!DistantRecord(row) || !KnownYear(row.Year)) &&
                            (Comparable(row) || WholeExact(row) || LongerPlausibleTitle(term, row)) &&
                            !(Id(row.ImdbId) != null && excluded.Contains(Id(row.ImdbId)) &&
                                KnownYear(row.Year) && row.Year != year.Value);
                        var rivals = decision.Candidates.Where(Relevant)
                            .Concat(plausible.Where(row => !SameIdentity(row) && !excluded.Contains(row.ImdbId))).ToList();
                        if (rivals.Count > 0 && rivals.All(IsKnownShort) &&
                            unresolved.All(reason => reason is "independent_identity_unverified" or "additional_identity_unverified") &&
                            confirmed.All(pair => SameIdentity(pair.Imdb) || (IsKnownShort(pair.Imdb) && IsKnownShort(pair.Tmdb))) &&
                            !HasAdjacentCanonicalRival(feature.Tmdb, tv, wholeKey))
                        {
                            var dated = tmdb.SearchDatedImportCandidates(term, year.Value, SearchLimit);
                            if (dated == null)
                            {
                                return Hold("provider_unavailable", "failed");
                            }

                            var primary = decision.Candidates.Where(row => row.TmdbId > 0).Concat(dated).ToList();
                            if (dated.Any(row => row == null || row.TmdbId <= 0))
                            {
                                return Hold("incomplete_candidate_page");
                            }

                            decision.Candidates.AddRange(dated.Select(MovieMetadataSearchService.MapTmdbTitle));
                            if (primary.GroupBy(row => row.TmdbId).Any(group => group.Select(row => (Id(row.ImdbId), row.Year)).Distinct().Count() != 1) ||
                                primary.Where(row => Id(row.ImdbId) != null).GroupBy(row => Id(row.ImdbId)).Any(group => group.Select(row => row.TmdbId).Distinct().Count() != 1))
                            {
                                return Hold("provider_identity_conflict");
                            }

                            if (dated.Count < SearchLimit && dated.Any(row => row.TmdbId == feature.Tmdb.TmdbId &&
                                Id(row.ImdbId) == Id(feature.Imdb.ImdbId) && row.Year == year.Value && WholeExact(row) && IsFeature(row)) &&
                                !dated.Any(row => Relevant(row) && !IsKnownShort(row)))
                            {
                                foreach (var item in terms)
                                {
                                    var final = imdb.GetMovieIdentityCohort(item.Key);
                                    if (!SameGeneration(final) || final.Candidates.Any(entry => entry == null) ||
                                        !final.Candidates.Select(Id).OrderBy(x => x, StringComparer.Ordinal)
                                            .SequenceEqual(item.Value.Candidates.Select(Id).OrderBy(x => x, StringComparer.Ordinal)))
                                    {
                                        return Hold("incomplete_candidate_page");
                                    }
                                }

                                var preview = Owned(feature.Imdb, feature.Tmdb, preferences.PrimarySource);
                                decision.Candidates.Insert(0, preview);
                                decision.Suggested = preview;
                                decision.Reason = "feature_length_preview";
                                return decision;
                            }
                        }
                    }
                }

                if (confirmed.Count != 1)
                {
                    if (confirmed.Count > 1)
                    {
                        decision.ReviewEvidence.Add($"{confirmed.Count} independently linked productions remain.");
                        decision.ReviewEvidence.AddRange(confirmed.Take(6).Select(pair => DescribeEvidence(pair.Tmdb)));
                    }

                    return PreviewOrHold(confirmed.Count > 1 ? "competing_identities" :
                        unresolved.Contains("unknown_year_identity_conflict") ? "unknown_year_identity_conflict" :
                        unresolved.FirstOrDefault() ?? (decision.Candidates.Count == 0 ? "no_candidates" : "requires_manual_review"));
                }

                var pair = confirmed[0];
                var prefix = WholeTitleKey(term);
                bool LongerOfficialName(Movie row) => new[] { row.Title, row.OriginalTitle }
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Select(WholeTitleKey)
                    .Any(name => name.StartsWith(prefix + " ", StringComparison.Ordinal));
                if (LongerOfficialName(pair.Imdb) && LongerOfficialName(pair.Tmdb) &&
                    tv.Any(row => row.TmdbId != pair.Tmdb.TmdbId && LongerOfficialName(row) &&
                        (!year.HasValue || !KnownYear(row.Year) || Math.Abs(row.Year - year.Value) <= 2)))
                {
                    return Hold("competing_identities");
                }

                // A ranked provider cap and hidden unverified rivals are
                // not proof of uniqueness. Preserve those limits for green
                // verification, but permit an explicitly unverified preview
                // only when both providers corroborate the exact dated
                // identity and no actual visible or known plausible rival
                // contradicts it. Hidden undated identities remain in the
                // evidence, not discarded or marked excluded.
                var needsReview = unresolved.Count > 0 || raw.Count >= SearchLimit;
                if (needsReview)
                {
                    var reason = unresolved.Contains("unknown_year_identity_conflict")
                        ? "unknown_year_identity_conflict"
                        : unresolved.FirstOrDefault() ?? "incomplete_candidate_page";
                    var acceptable = unresolved.All(value => value is
                        "independent_identity_unverified" or "unknown_year_identity_conflict" or "additional_identity_unverified");
                    // Only a fully linked, exact dated pair may outrank
                    // weaker catalogue evidence. Keep those rivals visible
                    // and retain review status. Missing data is not proof
                    // that a rival is a different or non-existent title.
                    var strongPair = CorroboratedRuntime(pair.Imdb, pair.Tmdb) &&
                        tv.Any(row => row.TmdbId == pair.Tmdb.TmdbId && Exact(row) && row.Year == year);
                    bool WeakerIndexed(Movie row) => strongPair && year.HasValue &&
                        (row.Year != year.Value || row.Runtime <= 0 || MateriallyShorter(row.Runtime, pair.Imdb.Runtime)) &&
                        !decision.Candidates.Any(other => other.TmdbId > 0 && Id(other.ImdbId) == Id(row.ImdbId) &&
                            (!KnownYear(other.Year) || other.Year == year.Value) && !MateriallyShorter(other.Runtime, pair.Tmdb.Runtime));
                    bool WeakerVisible(Movie row) => strongPair && year.HasValue &&
                        ((KnownYear(row.Year) && row.Year != year.Value && Id(row.ImdbId) == null) ||
                         (!KnownYear(row.Year) && Id(row.ImdbId) == null) ||
                         (Id(row.ImdbId) == null && MateriallyShorter(row.Runtime, pair.Tmdb.Runtime)) ||
                         (MateriallyShorter(row.Runtime, pair.Tmdb.Runtime) && indexed.Any(entry =>
                             Id(entry) == Id(row.ImdbId) && entry.TitleType == "short" && MateriallyShorter(entry.RuntimeMinutes, pair.Imdb.Runtime))));
                    var knownRival = plausible.Any(row =>
                        Id(row.ImdbId) != Id(pair.Imdb.ImdbId) &&
                        !excluded.Contains(row.ImdbId) && KnownYear(row.Year) && !WeakerIndexed(row));
                    var visibleRival = tv.Any(row => row.TmdbId != pair.Tmdb.TmdbId &&
                        Comparable(row) &&
                        !(Id(row.ImdbId) != null && excluded.Contains(Id(row.ImdbId)) &&
                          year.HasValue && KnownYear(row.Year) && row.Year != year.Value) &&
                        !DistantRecord(row) && !WeakerVisible(row));
                    var linkedRival = decision.Candidates.Any(row => row.TmdbId > 0 &&
                        row.TmdbId != pair.Tmdb.TmdbId && Comparable(row) &&
                        !(Id(row.ImdbId) != null && excluded.Contains(Id(row.ImdbId))) &&
                        !DistantRecord(row) && !WeakerVisible(row));
                    var shortenedTitleRival = decision.Candidates.Any(row => row.TmdbId > 0 &&
                        row.TmdbId != pair.Tmdb.TmdbId && !DistantRecord(row) && LongerPlausibleTitle(term, row));
                    if (shortenedTitleRival)
                    {
                        return PreviewOrHold("competing_identities");
                    }

                    if (!acceptable || bridgeUnresolved || knownRival || visibleRival || linkedRival ||
                        !year.HasValue || pair.Imdb.Year != year.Value || pair.Tmdb.Year != year.Value ||
                        !Exact(pair.Imdb) || !Exact(pair.Tmdb))
                    {
                        // A single independently linked, dated identity
                        // may support a BLUE preview despite weaker rivals.
                        // This is a separate preview gate, never an exclusion
                        // from the verified cohort or a relaxation of GREEN.
                        var wholeKey = WholeTitleKey(term);
                        bool WholeExact(Movie row) => Names(row).Any(name => WholeTitleKey(name) == wholeKey);
                        bool SameIdentity(Movie row) =>
                            (row.TmdbId > 0 && row.TmdbId == pair.Tmdb.TmdbId) ||
                            Id(row.ImdbId) == Id(pair.Imdb.ImdbId);
                        bool PotentialRival(Movie row) =>
                            Comparable(row) || LongerPlausibleTitle(term, row) || WholeExact(row);
                        bool StrongRival(Movie row) => !SameIdentity(row) && PotentialRival(row) &&
                            (row.Year == year || PremiereYear(row) == year ||
                             (!KnownYear(row.Year) && row.Runtime > 0 && !MateriallyShorter(row.Runtime, pair.Tmdb.Runtime)));

                        var previewEligible = !bridgeUnresolved && year.HasValue &&
                            pair.Imdb.Year == year.Value && pair.Tmdb.Year == year.Value &&
                            WholeExact(pair.Imdb) && WholeExact(pair.Tmdb) &&
                            (CanonicalWholeTitle(pair.Imdb, wholeKey) || CanonicalWholeTitle(pair.Tmdb, wholeKey)) &&
                            strongPair &&
                            unresolved.All(value => value is "independent_identity_unverified" or
                                "unknown_year_identity_conflict" or "additional_identity_unverified" or "provider_year_conflict") &&
                            !plausible.Any(row => !SameIdentity(row) && !excluded.Contains(row.ImdbId) && row.Year == year.Value) &&
                            !decision.Candidates.Any(row => StrongRival(row) &&
                                !(row.TmdbId == 0 && excluded.Contains(row.ImdbId)));

                        if (!previewEligible)
                        {
                            return PreviewOrHold(reason);
                        }

                        // Use the real dated provider response to corroborate
                        // the same primary identity, not a locally filtered
                        // copy of the broad page. Keep its evidence in review.
                        var dated = tmdb.SearchDatedImportCandidates(term, year.Value, SearchLimit);
                        if (dated == null)
                        {
                            return Hold("provider_unavailable", "failed");
                        }

                        if (dated.Any(row => row == null || row.TmdbId <= 0))
                        {
                            return Hold("incomplete_candidate_page");
                        }

                        var allPrimary = decision.Candidates.Where(row => row.TmdbId > 0).Concat(dated).ToList();
                        decision.Candidates.AddRange(dated.Select(MovieMetadataSearchService.MapTmdbTitle));
                        if (allPrimary.GroupBy(row => row.TmdbId)
                                .Any(group => group.Select(row => (Id(row.ImdbId), row.Year)).Distinct().Count() != 1) ||
                            allPrimary.Where(row => Id(row.ImdbId) != null).GroupBy(row => Id(row.ImdbId))
                                .Any(group => group.Select(row => row.TmdbId).Distinct().Count() != 1))
                        {
                            return Hold("provider_identity_conflict");
                        }

                        if (dated.Count >= SearchLimit ||
                            !dated.Any(row => row.TmdbId == pair.Tmdb.TmdbId &&
                                Id(row.ImdbId) == Id(pair.Imdb.ImdbId) && row.Year == year.Value && WholeExact(row)) ||
                            dated.Any(StrongRival))
                        {
                            return Hold(reason);
                        }
                    }

                    decision.Reason = reason;
                }

                // Recheck the generation after cross-provider/AKA requests;
                // do not merge evidence from an index refresh mid-decision.
                foreach (var item in terms)
                {
                    var finalCohort = imdb.GetMovieIdentityCohort(item.Key);
                    if (!SameGeneration(finalCohort) ||
                        finalCohort.Candidates.Any(entry => entry == null) ||
                        !finalCohort.Candidates.Select(Id).OrderBy(x => x, StringComparer.Ordinal)
                            .SequenceEqual(item.Value.Candidates.Select(Id).OrderBy(x => x, StringComparer.Ordinal)))
                    {
                        return Hold("incomplete_candidate_page");
                    }
                }

                var selected = Owned(pair.Imdb, pair.Tmdb, preferences.PrimarySource);
                decision.Candidates.Insert(0, selected);
                if (needsReview)
                {
                    decision.Suggested = selected;
                    return decision;
                }

                decision.Selected = selected;
                decision.Status = "confirmed";
                decision.Reason = "verified_canonical_identity";
                return decision;
            }
            catch (Exception ex) when (ex is ImdbMetadataServiceException or TmdbMetadataServiceException)
            {
                decision.ReviewEvidence.Add(ex is ImdbMetadataServiceException ? "IMDb metadata request failed." : "TMDb metadata request failed.");
                return Hold("provider_unavailable", "failed");
            }
        }
    }
}
