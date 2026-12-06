using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using MediaVision.Common.Http;
using MediaVision.Core.Movies;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MediaVision.Core.MetadataSource.Wikidata
{
    public interface IWikidataMovieLookup
    {
        WikidataMovieReview Search(string title);
        WikidataMovieReview Search(string title, int? year, CancellationToken cancellationToken);
        string TestConnection();
    }

    public sealed class WikidataMovieCandidate
    {
        public string EntityId { get; init; }
        public string Title { get; init; }
        public string[] Names { get; init; }
        public JObject Statements { get; init; }

        internal IEnumerable<JToken> Values(string property)
        {
            return (Statements[property] as JArray ?? new JArray())
                .Where(row => row["rank"]?.Value<string>() != "deprecated")
                .Where(row => row["value"]?["type"]?.Value<string>() == "value")
                .Select(row => row["value"]?["content"])
                .Where(value => value != null);
        }

        internal string Describe()
        {
            var imdb = Values("P345").Where(v => v.Type == JTokenType.String).Select(v => v.Value<string>()).Where(v => Regex.IsMatch(v, @"^tt[0-9]{7,10}$")).Distinct();
            var tmdb = Values("P4947").Where(v => v.Type == JTokenType.String).Select(v => v.Value<string>()).Where(v => Regex.IsMatch(v, @"^[1-9][0-9]{0,9}$")).Distinct();
            var dates = (Statements["P577"] as JArray ?? new JArray())
                .Where(row => row["rank"]?.Value<string>() != "deprecated" && row["value"]?["type"]?.Value<string>() == "value")
                .Select(row => (Row: row, Date: row["value"]?["content"] as JObject))
                .Where(v => !string.IsNullOrWhiteSpace(v.Date?["time"]?.Value<string>()))
                .Select(v => $"{v.Date["time"]} (precision {v.Date["precision"]}; place {Join(ItemValues(v.Row["qualifiers"], "P291"))})")
                .Distinct();
            var runtimes = Values("P2047").OfType<JObject>().Select(v => (Amount: v["amount"]?.Value<string>(), Unit: v["unit"]?.Value<string>()))
                .Where(v => v.Unit == "http://www.wikidata.org/entity/Q7727" && decimal.TryParse(v.Amount, NumberStyles.Number, CultureInfo.InvariantCulture, out var minutes) && minutes > 0)
                .Select(v => v.Amount.TrimStart('+') + " min").Distinct();
            var referenced = Statements.Properties().SelectMany(p => p.Value as JArray ?? new JArray())
                .Count(row => row["rank"]?.Value<string>() != "deprecated" && row["references"] is JArray references && references.Count > 0);
            var fields = new[] { Join(imdb), Join(tmdb), Join(dates), Join(runtimes) };
            var aliases = Join(Names.Where(name => name != Title));
            var types = Values("P31").Where(v => v.Type == JTokenType.String).Select(v => v.Value<string>()).Distinct().ToArray();
            var classification = types.Contains("Q21191270") ? " (also classified as a television episode)" : string.Empty;
            var sources = Join(new[] { "P345", "P4947", "P577", "P2047" }.SelectMany(property =>
                (Statements[property] as JArray ?? new JArray()).Where(row => row["rank"]?.Value<string>() != "deprecated")
                .SelectMany(row => row["references"] as JArray ?? new JArray())
                .SelectMany(reference => ItemValues(reference["parts"], "P248"))
                .Select(id => $"{property}: {id}")).Distinct());
            return $"Wikidata {EntityId}: {Title}; other names {aliases}; classifications {Join(types)}{classification}; IMDb {fields[0]}; TMDb {fields[1]}; reported release events {fields[2]}; duration {fields[3]}; {referenced} referenced statements; stated-in sources {sources}.";
        }

        private static IEnumerable<string> ItemValues(JToken parts, string property)
        {
            return (parts as JArray ?? new JArray())
                .Where(row => row["property"]?["id"]?.Value<string>() == property && row["value"]?["type"]?.Value<string>() == "value")
                .Select(row => row["value"]?["content"]?.Value<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct();
        }

        private static string Join(IEnumerable<string> values)
        {
            var names = values.Take(5).Select(value => value.Length <= 180 ? value : value[..180] + "…").ToArray();
            return names.Length == 0 ? "unknown" : string.Join(", ", names);
        }
    }

    public sealed class WikidataMovieReview
    {
        public string Status { get; init; }
        public bool Limited { get; init; }
        public int Requests { get; set; }
        public bool Cached { get; set; }
        public IReadOnlyList<WikidataMovieCandidate> Candidates { get; init; } = Array.Empty<WikidataMovieCandidate>();

        public IEnumerable<string> Describe()
        {
            if (Status == "disabled")
            {
                yield break;
            }

            if (Status != "ok")
            {
                yield return $"Wikidata advisory lookup: {Status.Replace('_', ' ')}. No identity conclusion.";
                yield break;
            }

            yield return "Wikidata advisory only: copied IDs, community statements and release events do not independently verify identity or original premiere.";
            if (Limited)
            {
                yield return "Wikidata returned a bounded or incomplete page; other productions may exist.";
            }

            if (Candidates.Count == 0)
            {
                yield return "No exact film-title lead was returned by Wikidata; this does not exclude other productions.";
            }

            foreach (var candidate in Candidates.Take(5))
            {
                yield return candidate.Describe();
            }

            if (Candidates.Count > 5)
            {
                yield return "Additional Wikidata leads are omitted from this tooltip.";
            }
        }
    }

    // Auto-discovered singleton. Read-only and independent of IMDb/Series.
    public sealed class WikidataMovieLookup : IWikidataMovieLookup
    {
        private const int SearchLimit = 10;
        private const int DetailLimit = 5;
        private const int QueueLimit = 6;
        private const int MaxResponseBytes = 1024 * 1024;
        private const int LookupBudgetSeconds = 18;
        private const int CacheLimit = 64;
        private const int MaxCachedEvidenceChars = 65536;
        private const string Endpoint = "https://www.wikidata.org/w/rest.php/wikibase/v1";
        private const string UserAgent = "MediaVision-Wikidata/1.0 (https://github.com/zemerdon/media-vision-native/issues)";
        private static readonly HashSet<string> FilmTypes = new HashSet<string>
        {
            "Q11424", "Q24869", "Q24862", "Q506240", "Q202866", "Q93204", "Q29168811"
        };

        private static readonly string[] EvidenceProperties = { "P31", "P1476", "P577", "P2047", "P345", "P4947" };
        private readonly IHttpClient _http;
        private readonly IMovieMetadataPreferencesService _preferences;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly Dictionary<string, (DateTimeOffset Expires, WikidataMovieReview Review)> _cache = new Dictionary<string, (DateTimeOffset, WikidataMovieReview)>();
        private int _queued;
        private int _requests;
        private DateTimeOffset _blockedUntil = DateTimeOffset.MinValue;

        public WikidataMovieLookup(IHttpClient http, IMovieMetadataPreferencesService preferences)
        {
            _http = http;
            _preferences = preferences;
        }

        public string TestConnection()
        {
            return Execute(() =>
            {
                // Verify the actual REST search route, not an unrelated
                // Action API site-info endpoint. No additional detail calls.
                var response = Read("/search/items?q=film&language=en&limit=1", TimeSpan.FromSeconds(5), out var status);
                return response?["results"] is JArray
                    ? Result("ok") : Result(status == "ok" ? "invalid_response" : status);
            }).Status;
        }

        public WikidataMovieReview Search(string title) => Search(title, null, CancellationToken.None);

        public WikidataMovieReview Search(string title, int? year, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 180)
            {
                return Result("invalid_title");
            }

            WikidataMovieReview SearchQueued()
            {
                var term = title.Trim();
                var key = $"{term.ToUpperInvariant()}|{year?.ToString(CultureInfo.InvariantCulture)}";
                if (_cache.TryGetValue(key, out var cached) && cached.Expires > DateTimeOffset.UtcNow)
                {
                    return new WikidataMovieReview
                    {
                        Status = cached.Review.Status,
                        Limited = cached.Review.Limited,
                        Candidates = cached.Review.Candidates,
                        Cached = true
                    };
                }

                var review = SearchUncached(term, year, cancellationToken);
                if (review.Status == "ok" && !review.Limited && review.Candidates.Sum(row => row.Statements.ToString(Formatting.None).Length + row.Names.Sum(name => name.Length)) <= MaxCachedEvidenceChars)
                {
                    if (_cache.Count >= CacheLimit)
                    {
                        _cache.Remove(_cache.OrderBy(item => item.Value.Expires).First().Key);
                    }

                    _cache[key] = (DateTimeOffset.UtcNow.AddMinutes(10), review);
                }

                return review;
            }

            return Execute(SearchQueued, cancellationToken);
        }

        private WikidataMovieReview Execute(Func<WikidataMovieReview> operation, CancellationToken cancellationToken = default)
        {
            if (_preferences.Get()?.WikidataEnabled != true)
            {
                return Result("disabled");
            }

            // Bound admission across concurrent clients. The import UI uses
            // an independent secondary lane, so waiting does not consume a
            // primary scan slot. Cancellation never leaves a queued request.
            if (Interlocked.Increment(ref _queued) > QueueLimit)
            {
                Interlocked.Decrement(ref _queued);
                return Result("queue_full");
            }

            var entered = false;
            try
            {
                entered = _gate.Wait(TimeSpan.FromSeconds(40), cancellationToken);
                if (!entered)
                {
                    return Result("queue_timeout");
                }

                if (_preferences.Get()?.WikidataEnabled != true)
                {
                    return Result("disabled");
                }

                cancellationToken.ThrowIfCancellationRequested();
                _requests = 0;
                var result = operation();
                result.Requests = _requests;
                return result;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return Result("cancelled");
            }
            catch (Exception)
            {
                _blockedUntil = DateTimeOffset.UtcNow.AddSeconds(15);
                var result = Result("provider_unavailable");
                result.Requests = _requests;
                return result;
            }
            finally
            {
                if (entered)
                {
                    _gate.Release();
                }

                Interlocked.Decrement(ref _queued);
            }
        }

        private static WikidataMovieReview Result(string status) => new WikidataMovieReview { Status = status };

        private JObject Read(string path, TimeSpan timeout, out string status, CancellationToken cancellationToken = default)
        {
            if (_preferences.Get()?.WikidataEnabled != true)
            {
                status = "disabled";
                return null;
            }

            if (DateTimeOffset.UtcNow < _blockedUntil)
            {
                status = "backoff";
                return null;
            }

            // Native REST is the sole normal read path, not a fallback
            // after a rejected Action API request. All requests share
            // throttling and backoff; never retry via another endpoint.
            var request = new HttpRequest(Endpoint + path, HttpAccept.Json);
            request.Headers.Set("User-Agent", UserAgent);
            request.RateLimit = TimeSpan.FromSeconds(1);
            request.AllowAutoRedirect = false;
            request.SuppressHttpError = true;
            request.LogResponseContent = false;
            request.LogHttpError = false;
            request.StoreRequestCookie = false;
            request.StoreResponseCookie = false;
            request.RequestTimeout = timeout;
            cancellationToken.ThrowIfCancellationRequested();
            _requests++;
            var response = cancellationToken.CanBeCanceled
                ? _http.GetAsync(request, cancellationToken).GetAwaiter().GetResult()
                : _http.Get(request);
            if (response == null)
            {
                status = "provider_unavailable";
                return null;
            }

            if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
            {
                Backoff(response.Headers["Retry-After"]);
                status = "rate_limited";
                return null;
            }

            if (response.StatusCode != HttpStatusCode.OK || response.ResponseData == null || response.ResponseData.Length > MaxResponseBytes)
            {
                _blockedUntil = DateTimeOffset.UtcNow.AddSeconds(15);
                status = "provider_unavailable";
                return null;
            }

            var document = JObject.Parse(response.Content);
            if (document["error"] != null)
            {
                Backoff(response.Headers["Retry-After"]);
                status = document["error"]?["code"]?.Value<string>() switch
                {
                    "maxlag" => "provider_lag",
                    "ratelimited" => "rate_limited",
                    _ => "invalid_response"
                };
                return null;
            }

            status = "ok";
            return document;
        }

        private void Backoff(string value)
        {
            var now = DateTimeOffset.UtcNow;
            var until = now.AddSeconds(30);
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds >= 0)
            {
                until = now.AddSeconds(Math.Max(seconds, 5));
            }
            else if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date) && date > until)
            {
                until = date;
            }

            _blockedUntil = until;
        }

        private WikidataMovieReview SearchUncached(string term, int? year, CancellationToken cancellationToken)
        {
            var clock = Stopwatch.StartNew();
            var observations = new List<JToken>();
            var limited = false;
            string status;
            TimeSpan Remaining() => TimeSpan.FromSeconds(LookupBudgetSeconds) - clock.Elapsed;
            var key = MovieImportDecisionEngine.WholeTitleKey(term);
            string Description(JToken row) => row["description"]?["value"]?.Value<string>() ?? string.Empty;
            bool FilmHint(JToken row) => Regex.IsMatch(Description(row), @"\b(film|movie|documentary)\b", RegexOptions.IgnoreCase);
            bool YearHint(JToken row) => year.HasValue && Regex.IsMatch(Description(row), $@"\b{year.Value}\b");
            int Priority(JToken row)
            {
                var label = row["display-label"]?["value"]?.Value<string>();
                var matched = row["match"]?["text"]?.Value<string>();

                // Discovery order only: no description or ranking is identity evidence.
                return (MovieImportDecisionEngine.WholeTitleKey(label) == key || MovieImportDecisionEngine.WholeTitleKey(matched) == key ? 4 : 0) +
                    (FilmHint(row) ? 4 : 0) + (YearHint(row) ? 6 : 0);
            }

            var queries = new List<string> { term };
            if (year.HasValue)
            {
                queries.Add($"{term} {year.Value}");
                queries.Add($"{term} {year.Value} film");
            }

            for (var i = 0; i < queries.Count; i++)
            {
                // A third query is useful only if the first two did not
                // return a plausible film/year description. All actual leads
                // are retained and omitted detail requests mark the set limited.
                if (i == 2 && observations.Any(row => FilmHint(row) && YearHint(row)))
                {
                    break;
                }

                var remaining = Remaining();
                if (remaining.TotalSeconds < 4)
                {
                    limited = true;
                    break;
                }

                var search = Read(
                    $"/search/items?q={Uri.EscapeDataString(queries[i])}&language=en&limit={SearchLimit}",
                    TimeSpan.FromSeconds(Math.Min(5, remaining.TotalSeconds - 2)),
                    out status,
                    cancellationToken);
                if (search == null)
                {
                    return Result(status);
                }

                if (search["results"] is not JArray rows || rows.Count > SearchLimit ||
                    rows.Any(row => !Regex.IsMatch(row["id"]?.Value<string>() ?? "", @"^Q[1-9][0-9]{0,14}$")))
                {
                    return Result("invalid_response");
                }

                observations.AddRange(rows);
                limited |= rows.Count >= SearchLimit || search["continue"] != null;
            }

            var ids = observations.GroupBy(row => row["id"].Value<string>())
                .OrderByDescending(group => group.Max(Priority)).Select(group => group.Key).ToArray();
            var entities = new JObject();
            foreach (var id in ids.Take(DetailLimit))
            {
                var remaining = Remaining();
                if (remaining.TotalSeconds < 2)
                {
                    limited = true;
                    break;
                }

                var detail = Read("/entities/items/" + id, TimeSpan.FromSeconds(Math.Min(5, remaining.TotalSeconds - 1)), out status, cancellationToken);
                if (detail == null)
                {
                    return Result(status);
                }

                entities[id] = detail;
            }

            return ParseReview(term, ids, new JObject { ["entities"] = entities }, limited || ids.Length > DetailLimit);
        }

        internal static WikidataMovieReview ParseReview(string term, IEnumerable<string> ids, JObject document, bool limited)
        {
            if (document["entities"] is not JObject entities)
            {
                return Result("invalid_response");
            }

            var key = MovieImportDecisionEngine.WholeTitleKey(term);
            var candidates = new List<WikidataMovieCandidate>();
            foreach (var id in ids.Distinct())
            {
                if (entities[id] is not JObject entity || entity["id"]?.Value<string>() != id || entity["statements"] is not JObject claims)
                {
                    limited = true;
                    continue;
                }

                var statements = new JObject();
                foreach (var property in EvidenceProperties)
                {
                    if (claims[property] is JArray rows)
                    {
                        statements[property] = rows.DeepClone();
                    }
                }

                var title = entity["labels"]?["en"]?.Value<string>() ?? entity["labels"]?["mul"]?.Value<string>();
                var sharedLabel = entity["labels"]?["mul"]?.Value<string>();
                var aliases = new[] { "en", "mul" }.SelectMany(lang => entity["aliases"]?[lang] as JArray ?? new JArray()).Select(a => a.Value<string>());
                var official = (claims["P1476"] as JArray ?? new JArray()).Where(row => row["rank"]?.Value<string>() != "deprecated" && row["value"]?["type"]?.Value<string>() == "value")
                    .Select(row => row["value"]?["content"]?["text"]?.Value<string>());
                var names = new[] { title, sharedLabel }.Concat(aliases).Concat(official).Where(name => !string.IsNullOrWhiteSpace(name)).Distinct().ToArray();
                var candidate = new WikidataMovieCandidate { EntityId = id, Title = title ?? names.FirstOrDefault() ?? id, Names = names, Statements = statements };
                if (key.Length == 0 || !names.Any(name => MovieImportDecisionEngine.WholeTitleKey(name) == key))
                {
                    continue;
                }

                // Positive film classification only; missing types do not exclude rivals.
                if (!candidate.Values("P31").Any(v => v.Type == JTokenType.String && FilmTypes.Contains(v.Value<string>())))
                {
                    continue;
                }

                candidates.Add(candidate);
            }

            return new WikidataMovieReview { Status = "ok", Limited = limited, Candidates = candidates };
        }
    }
}
