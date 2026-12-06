#pragma warning disable SA1117, SA1500, SA1519
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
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
        public Series Suggested { get; set; }
        public int? LinkedTvdbId { get; set; }
        public List<string> ReviewEvidence { get; set; } = new List<string>();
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

        // These are narrowly scoped *suggestion* relationships, never
        // canonical proof, rival exclusions or a wider Add Series search.
        // A real dated season label and the same independently linked
        // TVDb/IMDb production must support every accepted variation.
        private static string[] VariationTokens(string title)
        {
            var normalized = Regex.Replace(title.Normalize(NormalizationForm.FormD), @"\p{M}", string.Empty)
                .Replace("&", " and ");
            normalized = Regex.Replace(normalized, "['’‘](?=\\p{L})", string.Empty);
            return Regex.Matches(normalized, @"[\p{L}\p{N}]+")
                .Select(match => match.Value.ToLowerInvariant()).ToArray();
        }

        private static string RomanNumber(string token) => token switch
        {
            "ii" => "2", "iii" => "3", "iv" => "4", "v" => "5",
            "vi" => "6", "vii" => "7", "viii" => "8", "ix" => "9",
            "x" => "10", _ => token
        };

        private static bool OneLetterEdit(string left, string right)
        {
            if (left.Length < 5 || right.Length < 5 ||
                !left.All(char.IsLetter) || !right.All(char.IsLetter) ||
                Math.Abs(left.Length - right.Length) > 1)
            {
                return false;
            }

            if (left.Length == right.Length)
            {
                var differences = Enumerable.Range(0, left.Length)
                    .Where(index => left[index] != right[index]).ToArray();
                return differences.Length == 1 ||
                    (differences.Length == 2 && differences[1] == differences[0] + 1 &&
                     left[differences[0]] == right[differences[1]] &&
                     left[differences[1]] == right[differences[0]]);
            }

            var longer = left.Length > right.Length ? left : right;
            var shorter = left.Length > right.Length ? right : left;
            return Enumerable.Range(0, longer.Length).Any(index => longer.Remove(index, 1) == shorter);
        }

        private static bool IsInitialism(string shortTitle, string[] longWords)
        {
            var compact = Regex.Replace(shortTitle.Trim(), @"[.\s]", string.Empty);
            return compact.Length is >= 3 and <= 6 &&
                compact.All(char.IsUpper) &&
                ((longWords.Length == compact.Length &&
                    compact.ToLowerInvariant() == string.Concat(longWords.Select(word => word[0]))) ||
                 (longWords.Length == compact.Length + 1 &&
                    longWords[0] == compact.ToLowerInvariant() &&
                    compact.ToLowerInvariant() == string.Concat(longWords.Skip(1).Select(word => word[0]))));
        }

        private static bool RelatedPhysicalLabel(string first, string second)
        {
            if (Key(first) == Key(second))
            {
                return true;
            }

            var a = VariationTokens(first);
            var b = VariationTokens(second);
            if (a.Length == 0 || b.Length == 0)
            {
                return false;
            }

            // A missing country disambiguator is a possible variant only
            // in the dated, independently linked suggestion path. Never
            // equate two explicitly different countries.
            bool RegionalSuffix(string longer, string shorter)
            {
                var match = Regex.Match(longer, @"\s*\((?:US|UK|AU|CA|NZ)\)\s*$", RegexOptions.IgnoreCase);
                return match.Success && Key(longer[..match.Index]) == Key(shorter);
            }

            if (RegionalSuffix(first, second) || RegionalSuffix(second, first) ||
                IsInitialism(first, b) || IsInitialism(second, a))
            {
                return true;
            }

            // Number equivalence only for the last token and a shared
            // nonempty title. Never conflate arbitrary roman-like words.
            if (a.Length == b.Length && a.Length >= 2 &&
                a.Take(a.Length - 1).SequenceEqual(b.Take(b.Length - 1)) &&
                RomanNumber(a[^1]) == RomanNumber(b[^1]))
            {
                return true;
            }

            if (a.Length != b.Length || a.Length < 2)
            {
                return false;
            }

            var different = Enumerable.Range(0, a.Length).Where(index => a[index] != b[index]).ToList();
            return different.Count == 1 && OneLetterEdit(a[different[0]], b[different[0]]);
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

        private static string ExactWords(string title) =>
            string.Join(" ", VariationTokens(SeriesImportDirectoryIdentity.Parse(title ?? string.Empty).Title));

        private static List<List<Series>> StandaloneTvdbPages(string term, int? year, ITvdbSeriesSearch tvdb,
            SeriesImportMatchDecision decision)
        {
            // SkyHook accepts text only; live probes show that year/exact
            // query parameters are ignored and even quoted text is ranked.
            // Put the actual observed year in the text; never invent a year.
            var refined = year.HasValue ? $"{term} {year.Value}" : term;
            var first = tvdb.SearchImportSeries(refined);
            var pages = new List<List<Series>> { first };
            void Observe(string query, List<Series> page)
            {
                decision.ReviewEvidence.Add(page == null
                    ? $"TVDb search ({query}): no valid response."
                    : $"TVDb search ({query}): {page.Count} raw rows{(page.Count >= 20 ? " (ranked response limit reached)" : string.Empty)}.");
            }

            Observe(refined, first);
            if (first == null || first.Any(row => row == null || row.TvdbId <= 0 || row.MetadataSource != SeriesMetadataSource.Tvdb))
            {
                return pages;
            }

            // The alternate form is a real independent query to the SAME
            // provider; it is not independent verification. Retain every
            // raw row, including aliases/dates that contradict the lead.
            var key = ExactWords(term);
            bool Relevant(Series row) => ExactWords(row.Title) == key &&
                (!year.HasValue || row.Year == year.Value);
            var fallback = year.HasValue ? term : string.Concat('"', term, '"');
            if ((first.Count >= 20 || !first.Any(Relevant)) &&
                !string.Equals(refined, fallback, StringComparison.OrdinalIgnoreCase))
            {
                var second = tvdb.SearchImportSeries(fallback);
                Observe(fallback, second);
                pages.Add(second);
            }

            return pages;
        }

        private static bool TryTvMazeRecovery(string term, int year, List<Series> original,
            ITvdbSeriesSearch tvdb, ITvMazeSeriesImdbCrosswalkLookup third, SeriesImportMatchDecision decision)
        {
            // No complete catalogue assertion from TVMaze's ranked results.
            // A genuine exact title/year lead must have one explicit TVDb ID.
            if (third == null)
            {
                return false;
            }

            try
            {
                var page = third.SearchImportIdentities(term);
                decision.ReviewEvidence.Add(page == null
                    ? "TVMaze title discovery returned no usable response."
                    : $"TVMaze title discovery returned {page.Count} ranked rows.");
                if (page == null || page.Count >= 10 || page.Any(row => row == null ||
                    string.IsNullOrWhiteSpace(row.Title) || !string.IsNullOrEmpty(row.FailureReason)))
                {
                    return false;
                }

                var exact = page.Where(row => ExactWords(row.Title) == ExactWords(term)).ToList();
                if (exact.Any(row => !row.Year.HasValue || !KnownYear(row.Year.Value)))
                {
                    return false;
                }

                var dated = exact.Where(row => row.Year == year).ToList();
                if (dated.Count != 1 || dated[0].TvdbId <= 0)
                {
                    return false;
                }

                var lead = dated[0];
                var proof = third.GetIdentity(lead.TvdbId);
                if (proof == null || proof.FailureReason != null || proof.TvdbId != lead.TvdbId ||
                    proof.Year != year || ExactWords(proof.Title) != ExactWords(term) ||
                    (!string.IsNullOrWhiteSpace(lead.ImdbId) && !SameId(lead.ImdbId, proof.ImdbId)))
                {
                    return false;
                }

                var detail = tvdb.GetImportSeriesByTvdbId(lead.TvdbId);
                bool Valid(Series row) => row != null && row.TvdbId > 0 &&
                    row.MetadataSource == SeriesMetadataSource.Tvdb && HasConsistentDisplayYear(row) &&
                    (string.IsNullOrEmpty(row.ImdbId) || Regex.IsMatch(row.ImdbId, @"^tt\d{7,}$"));
                if (!Valid(detail) || detail.TvdbId != lead.TvdbId || detail.Year != year ||
                    (!string.IsNullOrWhiteSpace(detail.ImdbId) && !string.IsNullOrWhiteSpace(proof.ImdbId) &&
                    !SameId(detail.ImdbId, proof.ImdbId)))
                {
                    return false;
                }

                var canonical = SeriesImportDirectoryIdentity.Parse(detail.Title).Title;
                if (!ValidLabel(canonical) ||
                    (ExactWords(canonical) != ExactWords(term) &&
                     (string.IsNullOrWhiteSpace(detail.ImdbId) || !SameId(detail.ImdbId, proof.ImdbId))))
                {
                    // Different canonical names need a consistent secondary
                    // cross-reference in both actual records, not just a
                    // copied TVDb ID. No IMDb API is queried.
                    return false;
                }

                // Even when the canonical title differs, the exact TVMaze
                // title, direct crosswalk and actual TVDb title page must
                // support the SAME production. No synthetic alias or year.
                var corroboration = tvdb.SearchImportSeries($"{canonical} {year}");
                if (corroboration == null || corroboration.Count >= 20 ||
                    corroboration.Any(row => !Valid(row)) ||
                    !corroboration.Any(row => row.TvdbId == detail.TvdbId && row.Year == year &&
                        ExactWords(row.Title) == ExactWords(detail.Title) && row.ImdbId == detail.ImdbId))
                {
                    return false;
                }

                var observations = original.Concat(corroboration).ToList();
                if (observations.Any(row => !Valid(row) ||
                    (row.TvdbId == detail.TvdbId && (row.Year != year || row.ImdbId != detail.ImdbId ||
                        ExactWords(row.Title) != ExactWords(detail.Title))) ||
                    (row.TvdbId != detail.TvdbId &&
                        ((!string.IsNullOrWhiteSpace(detail.ImdbId) && SameId(row.ImdbId, detail.ImdbId)) ||
                         ((!KnownYear(row.Year) || row.Year == year) &&
                           (Key(SeriesImportDirectoryIdentity.Parse(row.Title).Title, true) == Key(term, true) ||
                            Key(SeriesImportDirectoryIdentity.Parse(row.Title).Title, true) == Key(canonical, true)))))))
                {
                    return false;
                }

                // Preserve actual candidates, including rivals. A direct
                // TVDb record remains the owning identity, not TVMaze.
                decision.Candidates = decision.Candidates.Concat(corroboration).Append(detail)
                    .GroupBy(row => row.TvdbId).Select(group => group.First()).ToList();
                decision.Suggested = detail;
                decision.ReviewEvidence.Add($"TVMaze exact title and premiere corroborate TVDb {detail.TvdbId}; fresh TVDb detail and canonical title search agree. Ranked searches may omit other identities; review this BLUE suggestion.");
                return true;
            }
            catch (Exception)
            {
                decision.ReviewEvidence.Add("TVMaze recovery unavailable; original decision retained.");
                return false;
            }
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

            var standaloneTvdb = preferences.TvdbEnabled && !preferences.ImdbEnabled &&
                preferences.PrimarySource == SeriesMetadataSource.Tvdb &&
                physicalKeys.Count == 1 && !request.TitleConflict && !request.YearConflict &&
                !request.EvidenceIncomplete && physicalYears.Count <= 1 &&
                physicalYears.All(KnownYear) && ExactWords(parent.Title) == ExactWords(request.SearchTerm);
            var tvPages = standaloneTvdb
                ? StandaloneTvdbPages(parent.Title, physicalYears.Count == 1 ? physicalYears[0] : (int?)null, tvdb, decision)
                : preferences.TvdbEnabled
                    ? labels.Select(label => label.Title).Append(request.SearchTerm)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Select(term => tvdb.SearchImportSeries(term)).ToList()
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
                // Single-provider evidence can support a preview, never a
                // verified identity. Keep complete physical title evidence
                // and require a non-truncated response from the enabled source.
                if (request.TitleConflict || physicalKeys.Count != 1)
                {
                    return Hold("physical_title_conflict");
                }

                if (tvSearchIncomplete)
                {
                    return Hold("provider_unavailable", "failed");
                }

                if ((preferences.TvdbEnabled && tvPages.Any(page => (!standaloneTvdb && page.Count >= 20) ||
                        page.Any(row => row == null || row.TvdbId <= 0 || row.MetadataSource != SeriesMetadataSource.Tvdb))) ||
                    (preferences.ImdbEnabled && (!cohortComplete || indexed.Any(row => row == null ||
                        row.Tconst <= 0 || !Types.Contains(row.TitleType)))))
                {
                    return Hold("incomplete_candidate_page");
                }

                var primary = decision.Candidates;
                string Identity(Series row) => row.MetadataSource == SeriesMetadataSource.Tvdb
                    ? row.TvdbId.ToString(CultureInfo.InvariantCulture) : row.ImdbId;
                bool ValidIdentity(Series row) => row.MetadataSource == preferences.PrimarySource &&
                    (row.MetadataSource == SeriesMetadataSource.Tvdb ? row.TvdbId > 0 : Regex.IsMatch(row.ImdbId ?? string.Empty, @"^tt\d{7,}$")) &&
                    (string.IsNullOrWhiteSpace(row.ImdbId) || Regex.IsMatch(row.ImdbId, @"^tt\d{7,}$"));
                if (primary.Any(row => !ValidIdentity(row)) ||
                    primary.GroupBy(Identity).Any(group => group.Select(row => (row.Year, row.ImdbId)).Distinct().Count() != 1) ||
                    primary.Where(row => !string.IsNullOrWhiteSpace(row.ImdbId)).GroupBy(row => row.ImdbId, StringComparer.OrdinalIgnoreCase)
                        .Any(group => group.Select(Identity).Distinct().Count() != 1))
                {
                    return Hold("provider_identity_conflict");
                }

                var comparable = primary.Where(row => rivalKeys.Contains(Key(SeriesImportDirectoryIdentity.Parse(row.Title ?? string.Empty).Title, true))).ToList();
                if (comparable.Any(row => !HasConsistentDisplayYear(row)))
                {
                    return Hold("provider_year_conflict");
                }

                var observed = physicalYears.Count == 1 ? physicalYears[0] : (int?)null;
                var exactNames = labels.Select(label => ExactWords(label.Title)).ToHashSet(StringComparer.Ordinal);
                var eligible = comparable.Where(row => physicalKeys.Contains(Key(SeriesImportDirectoryIdentity.Parse(row.Title ?? string.Empty).Title)) &&
                    (!standaloneTvdb || (exactNames.Count == 1 && exactNames.Contains(ExactWords(row.Title)))) &&
                    KnownYear(row.Year) && (observed.HasValue ? row.Year == observed.Value : !string.IsNullOrWhiteSpace(row.ImdbId)))
                    .GroupBy(Identity).Select(group => group.First()).ToList();
                if (standaloneTvdb)
                {
                    // Presentation only. All raw responses above remain
                    // available for contradictory IDs and rival checks.
                    decision.Candidates = comparable.Where(row => exactNames.Contains(ExactWords(row.Title)) &&
                        (!observed.HasValue || row.Year == observed.Value))
                        .GroupBy(Identity).Select(group => group.First()).ToList();
                }

                if (eligible.Count == 1 && !comparable.Any(row => Identity(row) != Identity(eligible[0]) &&
                    (!observed.HasValue || row.Year == observed.Value || (standaloneTvdb && !KnownYear(row.Year)))))
                {
                    var lead = eligible[0];
                    if (standaloneTvdb)
                    {
                        var rankedCap = tvPages.Any(page => page.Count >= 20);

                        // A ranked cap can hide identities. Only permit
                        // a BLUE preview when two real query forms both
                        // return the same exact record and direct detail
                        // corroborates it. Never declare complete evidence.
                        if (rankedCap && (tvPages.Count != 2 || !tvPages.All(page => page.Any(row =>
                            row.TvdbId == lead.TvdbId && row.Year == lead.Year &&
                            row.ImdbId == lead.ImdbId && ExactWords(row.Title) == ExactWords(lead.Title)))))
                        {
                            return Hold("incomplete_candidate_page");
                        }

                        var detail = tvdb.GetImportSeriesByTvdbId(lead.TvdbId);
                        if (detail == null)
                        {
                            return Hold("independent_identity_unverified");
                        }

                        if (!ValidIdentity(detail) || detail.TvdbId != lead.TvdbId || detail.Year != lead.Year ||
                            detail.ImdbId != lead.ImdbId || !HasConsistentDisplayYear(detail) ||
                            ExactWords(detail.Title) != ExactWords(lead.Title))
                        {
                            return Hold("provider_identity_conflict");
                        }

                        decision.ReviewEvidence.Add($"Direct TVDb record {detail.TvdbId} corroborates the exact title and provider year {detail.Year}.");
                        if (rankedCap)
                        {
                            decision.ReviewEvidence.Add("Ranked title results may omit other identities. This is an unverified BLUE suggestion, not a complete catalogue match.");
                        }
                    }

                    decision.Suggested = lead;
                    return Hold("standalone_primary_preview");
                }

                if (standaloneTvdb)
                {
                    if (eligible.Count == 0 && preferences.TvMazeEnabled && observed.HasValue &&
                        tvPages.All(page => page.Count < 20) &&
                        TryTvMazeRecovery(parent.Title, observed.Value, primary, tvdb, third, decision))
                    {
                        return Hold("tvmaze_recovery_preview");
                    }

                    if (eligible.Count > 0)
                    {
                        decision.ReviewEvidence.Add("Distinct same-title identities with a matching or unknown premiere year remain unresolved.");
                        return Hold("standalone_competing_identities");
                    }

                    return Hold(comparable.Count > 0 ? "year_mismatch" : "no_candidates",
                        comparable.Count == 0 ? "unmatched" : "review");
                }

                return Hold(primary.Count == 0 ? "no_candidates" : "independent_provider_disabled",
                    primary.Count == 0 ? "unmatched" : "review");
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
            var confirmed = new List<(Series Record, ImdbTitleEntry Title, bool Variation)>();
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

                // Import identity must use current provider records, not a locally
                // registered Series with potentially stale title/year metadata.
                var cross = tvdb.SearchImportSeries($"imdb:{id}");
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
                var exactPhysicalNames = physicalKeys.IsSubsetOf(nameKeys);
                var observedExact = labels.Skip(1).Where(label =>
                    label.Year == physicalYear && nameKeys.Contains(Key(label.Title))).ToList();
                var variation = !exactPhysicalNames && request.TitleConflict && physicalYear.HasValue &&
                    title.StartYear == physicalYear && record.Year == physicalYear &&
                    observedExact.Count > 0 &&
                    labels.All(label => nameKeys.Contains(Key(label.Title)) ||
                        observedExact.Any(observed => RelatedPhysicalLabel(label.Title, observed.Title))) &&
                    tvRows.Any(row => row.TvdbId == record.TvdbId && SameId(row.ImdbId, id) &&
                        row.Year == record.Year && HasConsistentDisplayYear(row));
                if (!nameKeys.Contains(Key(recordTitle)) || (!exactPhysicalNames && !variation))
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
                    (!variation && labels.Any(label => Key(label.Title) != Key(recordTitle)));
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

                confirmed.Add((record, title, variation));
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
            if (chosen.Variation)
            {
                decision.Suggested = selected;
                return Hold("physical_title_variation_unverified");
            }

            decision.Selected = selected;
            decision.Candidates = new List<Series> { selected };
            decision.LinkedTvdbId = chosen.Record.TvdbId;
            decision.Status = "confirmed";
            decision.Reason = "verified_canonical_identity";
            return decision;
        }
    }
}
