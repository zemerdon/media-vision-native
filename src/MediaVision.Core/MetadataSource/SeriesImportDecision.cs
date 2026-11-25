#pragma warning disable SA1117, SA1500, SA1519
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.Tv;

namespace MediaVision.Core.MetadataSource
{
    // One backend verdict for automatic folder selection. Provider results
    // remain candidates for manual review, never a ranking-based selection.
    public class SeriesImportMatchRequest
    {
        public string Folder { get; set; }
        public string SearchTerm { get; set; }
        public string[] Labels { get; set; } = Array.Empty<string>();
        public int[] Seasons { get; set; } = Array.Empty<int>();
        public int DatedSeasonCount { get; set; }
        public int EpisodeLabelCount { get; set; }
        public string[] EpisodeLabels { get; set; } = Array.Empty<string>();
        public bool YearConflict { get; set; }
        public bool TitleConflict { get; set; }
        public bool EvidenceIncomplete { get; set; }
    }

    public class SeriesImportMatchDecision
    {
        public string Reason { get; set; }
        public string Status { get; set; } = "review";
        public List<Series> Candidates { get; set; } = new List<Series>();
        public Series Selected { get; set; }
        public int? LinkedTvdbId { get; set; }
    }

    public static class SeriesImportDecisionEngine
    {
        private const int MaxRivals = 12;
        private static readonly string[] Types = { "tvSeries", "tvMiniSeries" };
        private static bool ValidLabel(string value) =>
            !string.IsNullOrWhiteSpace(value) && value.Length <= 120 && !value.Any(char.IsControl);

        private static bool KnownYear(int year) => year >= 1800 && year <= DateTime.UtcNow.Year + 2;

        // Match the API's all-year rival key exactly. Compact spelling is
        // never enough by itself to authorize an identity.
        private static string Key(string value, bool rival = false)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            value = value.Trim();
            if (rival)
            {
                foreach (var article in new[] { "The ", "An ", "A " })
                {
                    if (!value.StartsWith(article, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    value = value[article.Length..];
                    break;
                }
            }

            var result = new StringBuilder(value.Length);
            foreach (var c in value.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                if (c == '&')
                {
                    result.Append("and");
                }
                else if (char.IsLetterOrDigit(c))
                {
                    result.Append(char.ToLowerInvariant(c));
                }
            }

            return result.ToString();
        }

        private static string Id(ImdbTitleEntry title) => ImdbTsvReader.FormatTconst(title.Tconst);
        private static bool SameId(string first, string second) =>
            !string.IsNullOrWhiteSpace(first) && string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

        private static bool HasConsistentDisplayYear(Series candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate.Title))
            {
                return false;
            }

            var parsed = SeriesImportDirectoryIdentity.Parse(candidate.Title);
            return !parsed.Year.HasValue || parsed.Year == candidate.Year;
        }

        // A separate linked production can have inconsistent premiere labels
        // without competing with a much earlier/later physical production.
        // Require every known date on BOTH providers and their displayed
        // labels to lie on the same distant side of the observed year.
        // This is exclusion evidence, never a tolerance for selecting a title.
        private static bool IsDistantDatedRival(int physicalYear, ImdbTitleEntry title,
            Series record, IEnumerable<Series> visible, HashSet<string> names)
        {
            if (!KnownYear(title.StartYear) || !KnownYear(record.Year) ||
                Math.Abs(title.StartYear - physicalYear) <= 2 ||
                string.IsNullOrWhiteSpace(record.Title))
            {
                return false;
            }

            var direction = Math.Sign(title.StartYear - physicalYear);
            bool Distant(int year) => KnownYear(year) && (year - physicalYear) * direction > 2;
            bool Agrees(Series row)
            {
                if (row.MetadataSource != SeriesMetadataSource.Tvdb ||
                    row.TvdbId != record.TvdbId || !SameId(row.ImdbId, Id(title)) ||
                    row.Year != record.Year || !Distant(row.Year) ||
                    string.IsNullOrWhiteSpace(row.Title))
                {
                    return false;
                }

                var parsed = SeriesImportDirectoryIdentity.Parse(row.Title);
                return names.Contains(Key(parsed.Title)) &&
                    (!parsed.Year.HasValue || Distant(parsed.Year.Value));
            }

            return Agrees(record) && visible.Where(row => row.TvdbId == record.TvdbId).All(Agrees);
        }

        private static bool MatchesThird(TvMazeSeriesIdentityEvidence evidence, Series record,
            ImdbTitleEntry title, HashSet<string> names)
        {
            if (evidence == null || evidence.TvdbId != record.TvdbId ||
                !evidence.Year.HasValue || !KnownYear(evidence.Year.Value) ||
                !names.Contains(Key(SeriesImportDirectoryIdentity.Parse(evidence.Title ?? string.Empty).Title)) ||
                (!string.IsNullOrWhiteSpace(evidence.ImdbId) && !SameId(evidence.ImdbId, Id(title))))
            {
                return false;
            }

            // The independently linked production may have a pilot vs.
            // regular premiere year. Require TVMaze to agree with one
            // actual provider date, not a tolerance applied to other IDs.
            return evidence.Year == record.Year || evidence.Year == title.StartYear;
        }

        private static List<Series> CombineCandidates(SeriesMetadataPreferences preferences,
            List<Series> tvdb, List<ImdbTitleEntry> imdb)
        {
            var mapped = imdb.Where(row => row != null && row.Tconst > 0 &&
                                           !string.IsNullOrWhiteSpace(row.PrimaryTitle ?? row.OriginalTitle))
                .Select(row => SeriesSearchService.MapImdbSeries(Id(row), row)).ToList();
            var primary = preferences.PrimarySource == SeriesMetadataSource.Tvdb ? tvdb : mapped;
            var secondary = preferences.PrimarySource == SeriesMetadataSource.Tvdb ? mapped : tvdb;
            if (primary.Count > 0)
            {
                return primary;
            }

            return preferences.FallbackEnabled ? secondary : new List<Series>();
        }

        public static SeriesImportMatchDecision Decide(SeriesImportMatchRequest request,
            SeriesMetadataPreferences preferences, ISeriesImdbMetadataLookup imdb,
            ITvdbSeriesSearch tvdb, ITvMazeSeriesImdbCrosswalkLookup third)
        {
            var decision = new SeriesImportMatchDecision();
            SeriesImportMatchDecision Hold(string reason, string status = "review")
            {
                decision.Reason = reason;
                decision.Status = status;
                return decision;
            }

            if (request == null || !ValidLabel(request.Folder) || !ValidLabel(request.SearchTerm) ||
                request.Labels == null || request.Labels.Length > 5 ||
                request.Labels.Any(label => !ValidLabel(label)))
            {
                return Hold("invalid_physical_evidence");
            }

            var parent = SeriesImportDirectoryIdentity.Parse(request.Folder);
            var labels = request.Labels.Select(SeriesImportDirectoryIdentity.Parse).Prepend(parent).ToList();
            var physicalKeys = labels.Select(label => Key(label.Title)).ToHashSet(StringComparer.Ordinal);
            var rivalKeys = labels.Select(label => Key(label.Title, true)).ToHashSet(StringComparer.Ordinal);
            var physicalYears = labels.Where(label => label.Year.HasValue).Select(label => label.Year.Value).Distinct().ToList();

            var tvPages = preferences.TvdbEnabled
                ? labels.Select(label => label.Title).Append(request.SearchTerm)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Select(term => tvdb.SearchForNewSeries(term)).ToList()
                : new List<List<Series>>();
            var tvSearchIncomplete = tvPages.Any(page => page == null);
            var tv = tvPages.Where(page => page != null).SelectMany(page => page).ToList();
            var tvRows = tv.Where(row => row != null && row.TvdbId > 0 &&
                row.MetadataSource == SeriesMetadataSource.Tvdb).ToList();
            var terms = labels.Select(label => label.Title).Append(request.SearchTerm)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var indexed = new List<ImdbTitleEntry>();
            SeriesImdbIdentityCohort generation = null;
            var cohortComplete = preferences.ImdbEnabled;

            if (preferences.ImdbEnabled)
            {
                foreach (var term in terms)
                {
                    var cohort = imdb.GetSeriesIdentityCohort(term);
                    if (cohort == null)
                    {
                        cohortComplete = false;
                        break;
                    }

                    if (!cohort.Complete || cohort.Candidates == null ||
                        (generation != null && (generation.GenerationId != cohort.GenerationId ||
                            generation.IndexedSeries != cohort.IndexedSeries ||
                            generation.IndexedAliases != cohort.IndexedAliases)))
                    {
                        cohortComplete = false;
                        break;
                    }

                    generation = cohort;
                    indexed.AddRange(cohort.Candidates);
                }

                if (!cohortComplete)
                {
                    // Compatibility/display only. An old API or a partial
                    // search never masquerades as a complete all-year cohort.
                    indexed.AddRange(imdb.SearchTitlesWithDetails(request.SearchTerm, null, Types, 20) ?? new List<ImdbTitleEntry>());
                }
            }

            // Only an exact physical TVDb name with the same independently
            // reported TVMaze IMDb and TVDb IDs can introduce a name absent
            // from the official IMDb aliases. Enumerate the full canonical
            // cohort too; a newly linked title never hides other candidates.
            var verifiedAliases = new Dictionary<string, TvMazeSeriesIdentityEvidence>(StringComparer.OrdinalIgnoreCase);
            var bridgeUnresolved = false;
            string providerFailure = null;
            if (cohortComplete && preferences.TvMazeEnabled && preferences.TvdbEnabled &&
                !request.EvidenceIncomplete && !request.YearConflict && physicalYears.Count <= 1)
            {
                var leads = tvRows.Where(row => !string.IsNullOrWhiteSpace(row.ImdbId) &&
                    HasConsistentDisplayYear(row) &&
                    physicalKeys.Contains(Key(SeriesImportDirectoryIdentity.Parse(row.Title).Title)) &&
                    !indexed.Any(title => SameId(Id(title), row.ImdbId)) &&
                    (!physicalYears.Any() || row.Year == physicalYears[0]))
                    .GroupBy(row => row.TvdbId).Select(group => group.First()).ToList();
                if (leads.Count > MaxRivals)
                {
                    bridgeUnresolved = true;
                }
                else
                {
                    foreach (var lead in leads)
                    {
                        var proof = third.GetIdentity(lead.TvdbId);
                        if (!string.IsNullOrWhiteSpace(proof?.FailureReason))
                        {
                            providerFailure = proof.FailureReason;
                            continue;
                        }

                        if (proof?.TvdbId != lead.TvdbId || !SameId(proof.ImdbId, lead.ImdbId) ||
                            !KnownYear(lead.Year) || proof.Year != lead.Year ||
                            Key(SeriesImportDirectoryIdentity.Parse(proof.Title ?? string.Empty).Title) !=
                            Key(SeriesImportDirectoryIdentity.Parse(lead.Title).Title))
                        {
                            bridgeUnresolved = true;
                            continue;
                        }

                        var exact = imdb.GetSeries(lead.ImdbId);
                        if (exact == null || !SameId(Id(exact), lead.ImdbId) ||
                            !Types.Contains(exact.TitleType) || !KnownYear(exact.StartYear) ||
                            exact.StartYear != lead.Year || string.IsNullOrWhiteSpace(exact.PrimaryTitle))
                        {
                            bridgeUnresolved = true;
                            continue;
                        }

                        var linkedCohort = imdb.GetSeriesIdentityCohort(exact.PrimaryTitle);
                        if (linkedCohort == null || !linkedCohort.Complete || linkedCohort.Candidates == null ||
                            generation == null || linkedCohort.GenerationId != generation.GenerationId ||
                            linkedCohort.IndexedSeries != generation.IndexedSeries ||
                            linkedCohort.IndexedAliases != generation.IndexedAliases ||
                            !linkedCohort.Candidates.Any(title => SameId(Id(title), lead.ImdbId) &&
                                title.StartYear == exact.StartYear))
                        {
                            bridgeUnresolved = true;
                            continue;
                        }

                        indexed.AddRange(linkedCohort.Candidates);
                        verifiedAliases[lead.ImdbId] = proof;
                    }
                }
            }

            var candidates = indexed.Where(row => row != null && row.Tconst > 0 && Types.Contains(row.TitleType))
                .GroupBy(row => row.Tconst).ToList();
            decision.Candidates = CombineCandidates(preferences, tvRows, candidates.Select(g => g.First()).ToList());
            if (request.EvidenceIncomplete)
            {
                return Hold("incomplete_physical_evidence");
            }

            if (request.YearConflict || physicalYears.Count > 1 ||
                physicalYears.Any(year => !KnownYear(year)))
            {
                return Hold("season_directory_year_conflict");
            }

            if (physicalKeys.Contains(string.Empty) || Key(parent.Title) != Key(request.SearchTerm))
            {
                return Hold("physical_title_conflict");
            }

            if (request.TitleConflict && request.Labels.Length == 0)
            {
                return Hold("season_directory_title_conflict");
            }

            if (!preferences.ImdbEnabled || !preferences.TvdbEnabled)
            {
                return Hold("independent_provider_disabled");
            }

            // Directory title/year labels identify the production. The
            // contents and count of season directories, even if entirely
            // empty, belong to the separate post-import file mapper.
            int? physicalYear = physicalYears.Count == 1 ? physicalYears[0] : null;
            if (!cohortComplete)
            {
                return Hold("incomplete_candidate_page");
            }

            if (providerFailure != null)
            {
                return Hold(providerFailure, "failed");
            }

            if (tvSearchIncomplete)
            {
                return Hold("provider_unavailable", "failed");
            }

            if (bridgeUnresolved)
            {
                return Hold("additional_identity_unverified");
            }

            if (tvRows.GroupBy(row => row.TvdbId).Any(group => group.Select(row => (row.ImdbId, row.Year)).Distinct().Count() != 1) ||
                candidates.Any(g => g.Select(row => row.StartYear).Distinct().Count() != 1))
            {
                return Hold("provider_identity_conflict");
            }

            // Distant known-year rivals with no contrary provider evidence
            // are not the physical dated production. Unknown dates remain
            // rivals; a small date window only admits evidence to inspect,
            // never grants a match.
            var plausible = candidates.Select(g => g.First()).Where(row =>
                !physicalYear.HasValue || !KnownYear(row.StartYear) ||
                Math.Abs(row.StartYear - physicalYear.Value) <= 2 ||
                tvRows.Any(t => SameId(t.ImdbId, Id(row)) &&
                    (t.Year == physicalYear || t.Year != row.StartYear || !HasConsistentDisplayYear(t)))).ToList();
            if (plausible.Count == 0)
            {
                return Hold(decision.Candidates.Count == 0 ? "no_candidates" : "year_mismatch",
                    decision.Candidates.Count == 0 ? "unmatched" : "review");
            }

            if (plausible.Count > MaxRivals)
            {
                return Hold("competing_identities");
            }

            var capped = tvPages.Any(page => page.Count >= 20);
            var confirmed = new List<(Series Record, ImdbTitleEntry Title)>();
            var unresolved = new List<string>();
            var excludedTvdb = new HashSet<int>();
            var nameMismatch = false;
            foreach (var title in plausible)
            {
                var id = Id(title);
                var aliases = imdb.GetImportAlternateTitles(id);
                if (aliases == null || aliases.Any(alias => alias == null))
                {
                    unresolved.Add("independent_identity_unverified");
                    continue;
                }

                var names = new[] { title.PrimaryTitle, title.OriginalTitle }
                    .Concat(aliases.Select(alias => alias.Title))
                    .Where(name => !string.IsNullOrWhiteSpace(name)).ToList();
                verifiedAliases.TryGetValue(id, out var verifiedAlias);
                if (verifiedAlias != null)
                {
                    names.Add(verifiedAlias.Title);
                }

                var nameKeys = names.Select(name => Key(name)).ToHashSet(StringComparer.Ordinal);
                var cross = tvdb.SearchForNewSeriesByImdbId(id);
                if (cross == null || cross.Count != 1 || cross[0] == null)
                {
                    unresolved.Add("competing_identities");
                    continue;
                }

                var record = cross[0];
                if (record.MetadataSource != SeriesMetadataSource.Tvdb || record.TvdbId <= 0 ||
                    !SameId(record.ImdbId, id))
                {
                    unresolved.Add("provider_identity_conflict");
                    continue;
                }

                // A distant date disagreement on a separately identified
                // rival is not evidence that it shares the physical year.
                // Exact ID lookup, official name evidence and every visible
                // date must corroborate that exclusion.
                if (physicalYear.HasValue &&
                    IsDistantDatedRival(physicalYear.Value, title, record, tvRows, nameKeys))
                {
                    excludedTvdb.Add(record.TvdbId);
                    continue;
                }

                if (!HasConsistentDisplayYear(record))
                {
                    unresolved.Add("provider_identity_conflict");
                    continue;
                }

                // Positive evidence of a different known production year.
                if (physicalYear.HasValue && KnownYear(title.StartYear) &&
                    record.Year == title.StartYear && record.Year != physicalYear.Value)
                {
                    excludedTvdb.Add(record.TvdbId);
                    continue;
                }

                var recordTitle = SeriesImportDirectoryIdentity.Parse(record.Title ?? string.Empty).Title;
                if (!nameKeys.Contains(Key(recordTitle)) || !physicalKeys.IsSubsetOf(nameKeys))
                {
                    nameMismatch = true;
                    unresolved.Add("physical_title_conflict");
                    continue;
                }

                // A complete official cohort and visible exact linked
                // TVDb record can verify a single production without any
                // media files, including a yearless parent. No folder year
                // is invented; known provider dates must agree.
                var clearIdentity = plausible.Count == 1 &&
                    KnownYear(title.StartYear) && title.StartYear == record.Year &&
                    (!physicalYear.HasValue || title.StartYear == physicalYear.Value) &&
                    verifiedAlias == null && !request.TitleConflict &&
                    labels.All(label => Key(label.Title) == Key(recordTitle)) &&
                    tvRows.Any(row => row.TvdbId == record.TvdbId &&
                        SameId(row.ImdbId, id) && row.Year == record.Year &&
                        HasConsistentDisplayYear(row) &&
                        Key(SeriesImportDirectoryIdentity.Parse(row.Title).Title) == Key(recordTitle));

                var needsThird = verifiedAlias != null || (capped && !clearIdentity) ||
                    title.StartYear != record.Year ||
                    labels.Any(label => Key(label.Title) != Key(recordTitle));
                var evidence = verifiedAlias ?? (needsThird && preferences.TvMazeEnabled ? third.GetIdentity(record.TvdbId) : null);
                if (!string.IsNullOrWhiteSpace(evidence?.FailureReason))
                {
                    return Hold(evidence.FailureReason, "failed");
                }

                var thirdMatches = MatchesThird(evidence, record, title, nameKeys);

                // Unknown-year rival: independent exact canonical identity
                // and a corroborated nonmatching premiere can exclude it.
                if (physicalYear.HasValue && !KnownYear(title.StartYear) && KnownYear(record.Year) &&
                    record.Year != physicalYear.Value && thirdMatches && evidence.Year == record.Year)
                {
                    excludedTvdb.Add(record.TvdbId);
                    continue;
                }

                if (!KnownYear(title.StartYear) || !KnownYear(record.Year))
                {
                    // An absent premiere is unverified, not a demonstrated
                    // contradiction. Preserve strict review in either case.
                    unresolved.Add("provider_year_unverified");
                    continue;
                }

                if (physicalYear.HasValue && title.StartYear != physicalYear && record.Year != physicalYear)
                {
                    unresolved.Add("provider_year_conflict");
                    continue;
                }

                // Additional evidence is required for actual title aliases,
                // conflicting provider dates or a capped unresolved search.
                // Never use episode inventories to settle identity.
                if (needsThird && !thirdMatches)
                {
                    unresolved.Add(preferences.TvMazeEnabled ? "additional_identity_unverified" : "tvmaze_disabled");
                    continue;
                }

                confirmed.Add((record, title));
            }

            if (confirmed.Count != 1 || unresolved.Count > 0)
            {
                var reason = confirmed.Count > 1 || (confirmed.Count == 1 && unresolved.Count > 0)
                    ? "competing_identities" : unresolved.FirstOrDefault() ??
                        (nameMismatch ? "physical_title_conflict" : "independent_identity_unverified");
                if (reason == "provider_year_unverified")
                {
                    // A missing date must not obscure contradictory evidence
                    // found elsewhere in the same unresolved cohort.
                    reason = unresolved.FirstOrDefault(value => value != "provider_year_unverified") ?? reason;
                }

                return Hold(reason);
            }

            var chosen = confirmed[0];

            // Inspect all visible TVDb same-title/AKA rivals, including
            // records lacking an IMDb link. A coherent unrelated year can
            // exclude only a distinct dated production, never an unknown.
            foreach (var row in tvRows)
            {
                if (excludedTvdb.Contains(row.TvdbId))
                {
                    continue;
                }

                var name = SeriesImportDirectoryIdentity.Parse(row.Title ?? string.Empty).Title;
                if (!rivalKeys.Contains(Key(name, true)) && Key(name) != Key(SeriesImportDirectoryIdentity.Parse(chosen.Record.Title).Title))
                {
                    continue;
                }

                if (row.TvdbId == chosen.Record.TvdbId && SameId(row.ImdbId, Id(chosen.Title)))
                {
                    continue;
                }

                if (physicalYear.HasValue && KnownYear(row.Year) && row.Year != physicalYear.Value &&
                    HasConsistentDisplayYear(row) && !SameId(row.ImdbId, Id(chosen.Title)))
                {
                    continue;
                }

                return Hold("competing_identities");
            }

            var selected = preferences.PrimarySource == SeriesMetadataSource.Tvdb
                ? chosen.Record : SeriesSearchService.MapImdbSeries(Id(chosen.Title), chosen.Title);
            decision.Selected = selected;
            decision.Candidates = new List<Series> { selected };
            decision.LinkedTvdbId = chosen.Record.TvdbId;
            decision.Status = "confirmed";
            decision.Reason = "verified_canonical_identity";
            return decision;
        }
    }
}
