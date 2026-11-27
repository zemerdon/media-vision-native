#pragma warning disable SA1503, SA1513, SA1515, SA1203 // Local style issues only.
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace MediaVision.Api.V5.Diagnostics;

// Dedicated local diagnostic evidence only. No Series or Movies state is read
// from the other manager, and there are no destructive media operations.
public sealed class ContributionDiagnosticsStore
{
    private static readonly object Gate = new();
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false
    };
    private const int MaximumRowsPerPass = 10000;
    private const int MaximumRecordBytes = 32768;
    private readonly string _directory;
    private readonly string _controlPath;

    public ContributionDiagnosticsStore(string appDataPath)
    {
        _directory = Path.Combine(appDataPath, "diagnostics-contributions");
        _controlPath = Path.Combine(_directory, "capture-state.json");
    }

    public sealed class PassState
    {
        public string Manager { get; set; } = "";
        public string Provider { get; set; } = "";
        public string StartedUtc { get; set; } = "";
        public string? CompletedUtc { get; set; }
        public bool Active { get; set; }
        // RowCount remains the append-only lookup-event count. Unique folders
        // and repeats are computed from disk so a process restart is safe.
        public int RowCount { get; set; }
        public int UniqueFolderCount { get; set; }
        public int DuplicateEventCount { get; set; }
        public int WrongProviderCount { get; set; }
        public int ErrorCount { get; set; }
    }

    public sealed class CaptureControl
    {
        public int SchemaVersion { get; set; } = 1;
        public Dictionary<string, PassState> Passes { get; set; } = new();
    }

    public sealed class Candidate
    {
        public string Title { get; set; } = "";
        public int? Year { get; set; }
        public string? ImdbId { get; set; }
        public int? TvdbId { get; set; }
        public int? TmdbId { get; set; }
        public string? MetadataSource { get; set; }
        public decimal? Rating { get; set; }
        public List<int>? Seasons { get; set; }
        public List<string>? PreviewActors { get; set; }
    }

    public sealed class Evidence
    {
        public string Manager { get; set; } = "";
        public string Provider { get; set; } = "";
        public string Folder { get; set; } = "";
        public string Term { get; set; } = "";
        public int? Year { get; set; }
        public List<int>? ObservedSeasons { get; set; }
        public List<Candidate>? Candidates { get; set; }
        public string? SelectedImdbId { get; set; }
        public int? SelectedTvdbId { get; set; }
        public string? MatchReason { get; set; }
        public string? Error { get; set; }
        public int? ElapsedMs { get; set; }
        public string? CapturedUtc { get; set; }
        public bool? ProviderMismatch { get; set; }
    }

    private static string Key(string manager, string provider) =>
        (manager, provider) switch
        {
            ("series", "tvdb") => "series-tvdb",
            ("series", "imdb") => "series-imdb",
            ("movies", "imdb") => "movies-imdb",
            ("movies", "tmdb") => "movies-tmdb",
            _ => throw new ArgumentException("Unsupported manager/provider")
        };

    private static string DataFileName(string manager, string provider) =>
        Key(manager, provider) switch
        {
            "series-tvdb" => "series-tvdb.jsonl",
            "series-imdb" => "series-imdb.jsonl",
            "movies-imdb" => "movies-imdb.jsonl",
            "movies-tmdb" => "movies-tmdb.jsonl",
            _ => throw new ArgumentException("Unsupported manager/provider")
        };

    public static bool Valid(string manager, string provider) =>
        (manager == "series" && provider is ("tvdb" or "imdb")) ||
        (manager == "movies" && provider is ("imdb" or "tmdb"));

    private static string Short(string? value, int max = 260)
    {
        if (string.IsNullOrEmpty(value)) return "";
        // No arbitrary control characters, untrusted URLs or key-bearing data.
        var cleaned = new string(value.Where(c => !char.IsControl(c)).ToArray());
        return cleaned.Length <= max ? cleaned : cleaned[..max];
    }

    private static string FolderName(string? value)
    {
        var parts = (value ?? "").Replace('\\', '/').Split('/');
        return Short(parts.LastOrDefault(p => p.Length != 0), 220);
    }

    private CaptureControl ReadControl()
    {
        if (!File.Exists(_controlPath)) return new CaptureControl();
        var bytes = File.ReadAllBytes(_controlPath);
        if (bytes.Length > 1024 * 1024) throw new InvalidDataException("Diagnostic state too large");
        return JsonSerializer.Deserialize<CaptureControl>(bytes, Json) ?? new CaptureControl();
    }

    private void WriteControl(CaptureControl state)
    {
        Directory.CreateDirectory(_directory);
        var pending = _controlPath + ".tmp";
        File.WriteAllText(pending, JsonSerializer.Serialize(state, Json), new UTF8Encoding(false));
        File.Move(pending, _controlPath, true);
    }

    // Records remain append-only and auditable, but exports compare exactly
    // one latest observation per folder/provider. Never confuse retries,
    // remounts or manual re-searches with different library folders.
    private static List<Evidence> LatestPerFolder(IEnumerable<Evidence> rows) =>
        rows.GroupBy(r => r.Folder, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.Last()).ToList();

    private CaptureControl IncludeFolderCounts(CaptureControl state)
    {
        foreach (var pass in state.Passes.Values)
        {
            var file = Path.Combine(_directory, DataFileName(pass.Manager, pass.Provider));
            var latest = LatestPerFolder(ReadEvidence(file));
            pass.UniqueFolderCount = latest.Count;
            pass.DuplicateEventCount = Math.Max(0, pass.RowCount - latest.Count);
        }
        return state;
    }

    public CaptureControl Status()
    {
        lock (Gate) return IncludeFolderCounts(ReadControl());
    }

    public CaptureControl Begin(string manager, string provider)
    {
        if (!Valid(manager, provider)) throw new ArgumentException("Invalid manager/provider pair");
        lock (Gate)
        {
            var state = ReadControl();
            // Enforce one active provider per manager, without erasing the
            // other manager's passes or previously completed provider passes.
            foreach (var pass in state.Passes.Values.Where(p => p.Manager == manager && p.Active))
            {
                pass.Active = false;
                pass.CompletedUtc = DateTime.UtcNow.ToString("O");
            }
            var key = Key(manager, provider);
            // Explicit Begin clears only the selected pass; other pass records
            // remain available for later comparison and export.
            Directory.CreateDirectory(_directory);
            var path = Path.Combine(_directory, DataFileName(manager, provider));
            File.WriteAllText(path, "", new UTF8Encoding(false));
            state.Passes[key] = new PassState
            {
                Manager = manager, Provider = provider,
                StartedUtc = DateTime.UtcNow.ToString("O"), Active = true
            };
            WriteControl(state);
            return IncludeFolderCounts(state);
        }
    }

    public CaptureControl Stop(string manager)
    {
        if (manager is not ("series" or "movies")) throw new ArgumentException("Invalid manager");
        lock (Gate)
        {
            var state = ReadControl();
            foreach (var pass in state.Passes.Values.Where(p => p.Manager == manager && p.Active))
            {
                pass.Active = false;
                pass.CompletedUtc = DateTime.UtcNow.ToString("O");
            }
            WriteControl(state);
            return IncludeFolderCounts(state);
        }
    }

    public bool Record(Evidence evidence)
    {
        if (evidence == null || !Valid(evidence.Manager, evidence.Provider))
            throw new ArgumentException("Invalid manager/provider pair");
        lock (Gate)
        {
            var state = ReadControl();
            var key = Key(evidence.Manager, evidence.Provider);
            if (!state.Passes.TryGetValue(key, out var pass) || !pass.Active)
                return false;
            if (pass.RowCount >= MaximumRowsPerPass)
                throw new InvalidOperationException("Diagnostic pass has reached its row limit");
            var folder = FolderName(evidence.Folder);
            if (string.IsNullOrWhiteSpace(folder)) throw new ArgumentException("Missing folder");
            var candidates = (evidence.Candidates ?? new List<Candidate>()).Take(30)
                .Where(c => c != null)
                .Select(c => new Candidate
                {
                    Title = Short(c.Title),
                    Year = c.Year is > 1800 and < 2100 ? c.Year : null,
                    ImdbId = Short(c.ImdbId, 24),
                    TvdbId = c.TvdbId is > 0 ? c.TvdbId : null,
                    TmdbId = c.TmdbId is > 0 ? c.TmdbId : null,
                    MetadataSource = Short(c.MetadataSource, 20),
                    Rating = c.Rating is >= 0 and <= 10 ? c.Rating : null,
                    Seasons = c.Seasons?.Where(n => n is > 0 and <= 99).Distinct().Take(99).ToList(),
                    PreviewActors = c.PreviewActors?.Take(5).Select(n => Short(n, 100)).ToList()
                }).ToList();
            var providerMismatch = candidates.Any(c =>
                !string.IsNullOrEmpty(c.MetadataSource) &&
                !string.Equals(c.MetadataSource, evidence.Provider, StringComparison.OrdinalIgnoreCase));
            var clean = new Evidence
            {
                Manager = evidence.Manager, Provider = evidence.Provider,
                Folder = folder, Term = Short(evidence.Term),
                Year = evidence.Year is > 1800 and < 2100 ? evidence.Year : null,
                ObservedSeasons = evidence.ObservedSeasons?.Where(n => n is > 0 and <= 99).Distinct().Take(16).ToList(),
                Candidates = candidates,
                SelectedImdbId = Short(evidence.SelectedImdbId, 24),
                SelectedTvdbId = evidence.SelectedTvdbId is > 0 ? evidence.SelectedTvdbId : null,
                MatchReason = Short(evidence.MatchReason, 80),
                // Only stable error class/status, NEVER server-origin raw strings
                // that may contain API tokens or credential-bearing URLs.
                Error = string.IsNullOrEmpty(evidence.Error) ? null :
                    global::System.Text.RegularExpressions.Regex.IsMatch(
                        evidence.Error, "^HTTP_[0-9]{3}$") ? evidence.Error : "lookup_error",
                ElapsedMs = evidence.ElapsedMs is >= 0 and <= 300000 ? evidence.ElapsedMs : null,
                CapturedUtc = DateTime.UtcNow.ToString("O"),
                ProviderMismatch = providerMismatch
            };
            var line = JsonSerializer.Serialize(clean, Json);
            if (Encoding.UTF8.GetByteCount(line) > MaximumRecordBytes)
                throw new ArgumentException("Diagnostic lookup record too large");
            File.AppendAllText(Path.Combine(_directory, DataFileName(evidence.Manager, evidence.Provider)), line + "\n", new UTF8Encoding(false));
            pass.RowCount++;
            if (providerMismatch) pass.WrongProviderCount++;
            if (!string.IsNullOrEmpty(clean.Error)) pass.ErrorCount++;
            WriteControl(state);
            return true;
        }
    }

    private static List<Evidence> ReadEvidence(string path)
    {
        if (!File.Exists(path)) return new();
        var rows = new List<Evidence>();
        foreach (var line in File.ReadLines(path).Take(MaximumRowsPerPass))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var item = JsonSerializer.Deserialize<Evidence>(line, Json);
            if (item != null) rows.Add(item);
        }
        return rows;
    }

    public byte[] Export()
    {
        lock (Gate)
        {
            var state = IncludeFolderCounts(ReadControl());
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                void AddJson(string name, object value)
                {
                    var bytes = JsonSerializer.SerializeToUtf8Bytes(value,
                        new JsonSerializerOptions(Json) { WriteIndented = true });
                    var entry = zip.CreateEntry(name, CompressionLevel.Fastest);
                    using var writer = entry.Open();
                    writer.Write(bytes);
                }
                AddJson("manifest.json", new
                {
                    schemaVersion = 1,
                    product = "Media Vision",
                    generatedUtc = DateTime.UtcNow,
                    purpose = "Local engineering contribution; no automatic upload",
                    version = MediaVision.Common.EnvironmentInfo.BuildInfo.Version.ToString(),
                    dotnetRuntime = Environment.Version.ToString(),
                    os = global::System.Runtime.InteropServices.RuntimeInformation.OSDescription,
                    cpuCount = Environment.ProcessorCount,
                    workingSetBytes = Environment.WorkingSet,
                    managedHeapBytes = GC.GetTotalMemory(false),
                    capture = state
                });
                var comparison = new Dictionary<string, object>();
                foreach (var manager in new[] { "series", "movies" })
                {
                    var byProvider = new Dictionary<string, List<Evidence>>();
                    foreach (var provider in new[] { "tvdb", "imdb", "tmdb" })
                    {
                        if (!Valid(manager, provider)) continue;
                        var key = Key(manager, provider);
                        var rows = LatestPerFolder(ReadEvidence(Path.Combine(
                            _directory, DataFileName(manager, provider))));
                        if (state.Passes.ContainsKey(key))
                            AddJson(manager + "/" + provider + "-lookups.json", rows);
                        byProvider[provider] = rows;
                    }
                    // Compare lookup outcomes using folder basename and IDs;
                    // never assume TVDB and IMDb IDs are interchangeable.
                    var groups = byProvider.SelectMany(pair => pair.Value.Select(e => new
                    {
                        provider = pair.Key,
                        evidence = e
                    })).GroupBy(v => v.evidence.Folder, StringComparer.OrdinalIgnoreCase);
                    var differences = groups.Select(group =>
                    {
                        var providers = group.GroupBy(v => v.provider).ToDictionary(
                            g => g.Key, g => g.Last().evidence);
                        providers.TryGetValue("imdb", out var primary);
                        providers.TryGetValue(manager == "series" ? "tvdb" : "tmdb", out var secondary);
                        var identity = CrossProviderIdentityAssessment.Assess(primary, secondary);
                        return new
                        {
                            folder = group.Key,
                            providers,
                            hasMultipleProviders = group.Select(v => v.provider).Distinct().Count() > 1,
                            missingCandidateProvider = group.Any(v => v.evidence.Candidates?.Count == 0),
                            // A provider mismatch does not itself establish a bad identity.
                            hasProviderMismatch = group.Any(v => v.evidence.ProviderMismatch == true),
                            selectedImdbIdsDisagree = group
                                .Where(v => !string.IsNullOrWhiteSpace(v.evidence.SelectedImdbId))
                                .Select(v => v.evidence.SelectedImdbId)
                                .Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1,
                            primaryImdbAmbiguous = identity.PrimaryAmbiguous,
                            crossProviderIdentityCorroborated = identity.IdentityCorroborated,
                            conflictingAutoSelection = identity.ConflictingAutoSelection,
                            corroboratedImdbId = identity.CorroboratedImdbId
                        };
                    }).ToList();
                    AddJson("comparison/" + manager + ".json", differences);
                    comparison[manager] = new
                    {
                        foldersObserved = differences.Count,
                        comparedAcrossProviders = differences.Count(v => v.hasMultipleProviders),
                        noCandidateInAtLeastOnePass = differences.Count(v => v.missingCandidateProvider),
                        providerMismatches = differences.Count(v => v.hasProviderMismatch),
                        // ID disagreements require independent title verification.
                        selectedImdbIdDisagreements = differences.Count(v => v.selectedImdbIdsDisagree),
                        primaryImdbAmbiguities = differences.Count(v => v.primaryImdbAmbiguous),
                        crossProviderIdentityCorroborations = differences.Count(v => v.crossProviderIdentityCorroborated),
                        conflictingAutoSelections = differences.Count(v => v.conflictingAutoSelection),
                        lookupEvents = state.Passes.Values
                            .Where(p => p.Manager == manager).Sum(p => p.RowCount),
                        duplicateLookupEvents = state.Passes.Values
                            .Where(p => p.Manager == manager).Sum(p => p.DuplicateEventCount)
                    };
                }
                AddJson("summary.json", comparison);
                AddJson("README.json", new
                {
                    warning = "Cross-provider IMDb ID corroboration is diagnostic evidence, NOT ground truth or automatic import authorization. No match correctness percentage is claimed.",
                    privacy = "Folder basename and title evidence may reveal private library inventory. No credentials or full paths are intentionally included.",
                    limitations = "Pass labels reflect user-selected capture, not verified provider settings; source differences can be allowed fallback. Raw event counts include repeats, while lookup arrays and comparisons retain the latest result per folder/provider. ID disagreements require ground truth. Lookup timing is browser-observed; independent API internal SQLite timings require an API-specific contribution. TVDB results are not Sonarr's automatic selection.",
                    instructions = "Upload this ZIP to the Media Vision engineering discussion."
                });
            }
            return stream.ToArray();
        }
    }
}
