using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using MediaVision.Core.MetadataSource.Tmdb;

namespace MediaVision.Core.Movies
{
    public sealed class MovieImportDiscoveryPage
    {
        public string Term { get; set; }
        public int? Year { get; set; }
        public bool Capped { get; set; }
        public List<Movie> Candidates { get; set; }
    }

    public sealed class MovieImportDiscoveryResult
    {
        public string Status { get; set; } = "complete";
        public int Requests { get; set; }
        public int PlannedQueries { get; set; }
        public int CompletedQueries { get; set; }
        public List<MovieImportDiscoveryPage> Pages { get; } = new();
        public List<Movie> Corroborated { get; } = new();
        public List<string> Evidence { get; } = new();
    }

    // Read-only, deliberately separate from import decisions. Altered input is
    // discovery evidence only, never a title equivalence or a selected identity.
    public static class MovieImportDiscovery
    {
        private const int Limit = 20;
        private const int QueryBudget = 6;
        private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
        {
            "a", "an", "the", "of", "and", "in", "on", "with", "to", "for", "at"
        };

        public static IReadOnlyList<string> Plan(string term, int? year)
        {
            var words = Regex.Split(term.Trim(), @"\s+");
            var n = words.Length;
            var omitted = year.HasValue && n >= 3
                ? string.Join(" ", words.Where(word => word != year.Value.ToString(CultureInfo.InvariantCulture)))
                : string.Empty;
            var boundary = new List<string> { omitted };
            var internalQueries = new List<string> { omitted };
            if (n >= 3)
            {
                boundary.Add(string.Join(" ", words.Take(n - 1)));
                boundary.Add(string.Join(" ", words.Skip(1)));
                if (n >= 4)
                {
                    boundary.Add(string.Join(" ", words.Take(n - 2)));
                    boundary.Add(string.Join(" ", words.Skip(2)));
                }

                internalQueries.AddRange(Enumerable.Range(1, n - 2)
                    .Where(i => !Common.Contains(words[i]))
                    .OrderByDescending(i => words[i].Length)
                    .ThenBy(i => i)
                    .Take(3)
                    .Select(i => string.Join(" ", words.Where((word, index) => index != i))));
                internalQueries.Add(string.Join(" ", words.Take(n - 1)));
            }

            List<string> Dedup(IEnumerable<string> values) => values
                .Where(value => !string.IsNullOrWhiteSpace(value) && value != term && Regex.Split(value, @"\s+").Length >= 2)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(4).ToList();

            var a = Dedup(boundary);
            var b = Dedup(internalQueries);
            var initial = Enumerable.Range(0, Math.Max(a.Count, b.Count))
                .SelectMany(i => new[] { i < a.Count ? a[i] : null, i < b.Count ? b[i] : null })
                .Where(value => value != null)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(QueryBudget);

            var two = new[] { string.Join(" ", words.Take(n - 2)), string.Join(" ", words.Skip(2)) };
            var one = new[] { string.Join(" ", words.Take(n - 1)), string.Join(" ", words.Skip(1)) };
            return initial.OrderBy(value => value == omitted ? 0 : two.Contains(value) ? 1 : one.Contains(value) ? 2 : 3).ToList();
        }

        private static bool KnownYear(int year) => year >= 1800 && year <= DateTime.UtcNow.Year + 2;

        private static bool Valid(Movie row) => row != null && row.TmdbId > 0 && !string.IsNullOrWhiteSpace(row.Title);

        private static string[] Words(string value) => Regex.Matches(
                Regex.Replace((MovieMetadataSearchService.DecodeTitleAmpersand(value) ?? string.Empty).Replace("&", " and "), @"[\x27’‘](?=\p{L})", string.Empty),
                @"[\p{L}\p{N}]+")
            .Select(match => MovieMetadataSearchService.ExactTitleKey(match.Value))
            .Where(word => word.Length > 0).ToArray();

        private static (bool Edge, double Overlap) Relevance(string term, Movie movie)
        {
            var query = Words(term);
            var queryContent = query.Where(word => word != "and").ToArray();
            var best = 0d;
            var edge = false;
            foreach (var name in MovieMetadataSearchService.Names(movie))
            {
                var words = Words(name);
                var content = words.Where(word => word != "and").ToArray();
                var common = queryContent.GroupBy(word => word)
                    .Sum(group => Math.Min(group.Count(), content.Count(word => word == group.Key)));
                best = Math.Max(best, (double)common / Math.Max(1, Math.Max(queryContent.Length, content.Length)));
                edge |= words.Length >= 2 && query.Length - words.Length is > 0 and <= 2 &&
                        (query.Take(words.Length).SequenceEqual(words) || query.Skip(query.Length - words.Length).SequenceEqual(words));
            }

            return (edge, best);
        }

        private static bool Plausible(string term, int? year, Movie movie)
        {
            var score = Relevance(term, movie);
            return movie.Runtime >= 40 && KnownYear(movie.Year) &&
                   (!year.HasValue || movie.Year == year.Value) && (score.Edge || score.Overlap >= .55);
        }

        private static bool Agree(Movie observed, Movie detail)
        {
            return Valid(detail) && observed.TmdbId == detail.TmdbId &&
                   string.Equals(observed.Title, detail.Title, StringComparison.OrdinalIgnoreCase) &&
                   (string.IsNullOrWhiteSpace(observed.OriginalTitle) || string.Equals(observed.OriginalTitle, detail.OriginalTitle, StringComparison.OrdinalIgnoreCase)) &&
                   (string.IsNullOrWhiteSpace(observed.ImdbId) || string.Equals(observed.ImdbId, detail.ImdbId, StringComparison.OrdinalIgnoreCase)) &&
                   (!KnownYear(observed.Year) || observed.Year == detail.Year) &&
                   (observed.Runtime <= 0 || observed.Runtime == detail.Runtime) &&
                   (!(observed is MovieSearchCandidate a) || !(detail is MovieSearchCandidate b) ||
                    !a.LookupPremiere.HasValue || a.LookupPremiere == b.LookupPremiere);
        }

        public static MovieImportDiscoveryResult Execute(string term, int? year, ITmdbMovieMetadataLookup source, Action beforeRequest, CancellationToken cancellationToken)
        {
            var result = new MovieImportDiscoveryResult();
            term = MovieMetadataSearchService.DecodeTitleAmpersand(term)?.Trim();
            if (string.IsNullOrWhiteSpace(term) || term.Length > 120 || (year.HasValue && !KnownYear(year.Value)) ||
                Regex.IsMatch(term, @"^tt\d+$", RegexOptions.IgnoreCase))
            {
                result.Status = "invalid";
                return result;
            }

            var plan = Plan(term, year);
            result.PlannedQueries = plan.Count;
            List<Movie> Page(string query, int? date)
            {
                cancellationToken.ThrowIfCancellationRequested();
                beforeRequest();
                cancellationToken.ThrowIfCancellationRequested();
                result.Requests++;
                var rows = date.HasValue
                    ? source.SearchDatedImportCandidates(query, date.Value, Limit)
                    : source.SearchImportCandidates(query, null, Limit);
                result.Pages.Add(new MovieImportDiscoveryPage { Term = query, Year = date, Capped = rows?.Count >= Limit, Candidates = rows });
                if (rows == null || rows.Any(row => !Valid(row)))
                {
                    throw new TmdbMetadataServiceException("Incomplete Movie discovery page");
                }

                return rows;
            }

            try
            {
                // Recheck initial evidence on the server. A failed or nonempty
                // baseline is not an invitation to broaden an identity.
                var dated = year.HasValue ? Page(term, year) : new List<Movie>();
                var broad = Page(term, null);
                if (dated.Count != 0 || broad.Count != 0)
                {
                    result.Status = "not_empty";
                    return result;
                }

                foreach (var query in plan)
                {
                    Page(query, year);
                    result.CompletedQueries++;
                }

                // Every page remains available, including cap, unknown and
                // contradictory observations. Two details is a budget only.
                var groups = result.Pages.SelectMany(page => page.Candidates).GroupBy(row => row.TmdbId)
                    .Where(group => group.Any(row => Plausible(term, year, row)))
                    .Select(group => new
                    {
                        Rows = group.ToList(),
                        Score = group.Select(row => Relevance(term, row)).OrderByDescending(score => score.Edge).ThenByDescending(score => score.Overlap).First(),
                        Id = group.Key
                    })
                    .OrderByDescending(group => group.Score.Edge)
                    .ThenByDescending(group => group.Score.Overlap)
                    .ThenBy(group => group.Id)
                    .Take(2).ToList();

                foreach (var group in groups)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    beforeRequest();
                    cancellationToken.ThrowIfCancellationRequested();
                    result.Requests++;
                    var detail = source.GetByTmdbId(group.Id);
                    if (detail == null)
                    {
                        throw new TmdbMetadataServiceException("Unavailable Movie discovery detail");
                    }

                    if (group.Rows.All(row => Agree(row, detail)) && Plausible(term, year, detail))
                    {
                        result.Corroborated.Add(MovieMetadataSearchService.MapTmdbTitle(detail));
                    }
                    else
                    {
                        result.Evidence.Add($"TMDb {group.Id}: detail did not corroborate the observed metadata.");
                    }
                }

                result.Evidence.Add("Bounded discovery finished. Additional productions may exist; no match was selected.");
            }
            catch (TmdbMetadataServiceException)
            {
                result.Status = "partial";
                result.Evidence.Add("Provider lookup failed or was incomplete. Remaining requests stopped; retry later.");
            }

            return result;
        }
    }
}
