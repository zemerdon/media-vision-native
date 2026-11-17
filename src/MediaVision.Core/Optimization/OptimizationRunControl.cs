using System;
using System.Collections.Generic;
using System.Linq;

namespace MediaVision.Core.Optimization
{
    // Indexer-advertised releases, not verified downloads or replacement sizes.
    // Download URLs, credentials and full indexer responses stay server-side.
    public sealed class OptimizationReleaseCandidate
    {
        public string Title { get; set; }
        public string Indexer { get; set; }
        public string Quality { get; set; }
        public string Protocol { get; set; }
        public long? AdvertisedSizeBytes { get; set; }
        public int CustomFormatScore { get; set; }
    }

    // Safe, bounded decision diagnostics from this manager's release checks.
    // No download URL, API key or raw indexer response is retained.
    public sealed class OptimizationRejectedRelease
    {
        public string Title { get; set; }
        public string Indexer { get; set; }
        public string Code { get; set; }
        public string Reason { get; set; }
    }

    public sealed class OptimizationRejectionSummary
    {
        public string Code { get; set; }
        public string Example { get; set; }
        public int Count { get; set; }
    }

    public sealed class OptimizationResultCategoryCounts
    {
        public int Eligible { get; set; }
        public int NotEligible { get; set; }
        public int Failed { get; set; }
    }

    // Dry Run results are indexer search observations, NOT promised imports.
    public sealed class OptimizationScanResult
    {
        public string Title { get; set; }
        public int EligibleReleases { get; set; }
        public string SampleRelease { get; set; }
        public string Status { get; set; }
        public string Category { get; set; }
        public string Explanation { get; set; }
        public int FailedIndexerRequests { get; set; }
        public List<string> FailedIndexers { get; set; } = new List<string>();
        public List<OptimizationRejectionSummary> RejectionReasons { get; set; } =
            new List<OptimizationRejectionSummary>();
        public List<OptimizationRejectedRelease> RejectedSamples { get; set; } =
            new List<OptimizationRejectedRelease>();
        public long? CurrentFileBytes { get; set; }
        public string CurrentFile { get; set; }
        public int NotEligibleReleases { get; set; }
        public List<OptimizationReleaseCandidate> Candidates { get; set; } = new List<OptimizationReleaseCandidate>();
        public bool CandidatesTruncated { get; set; }
    }

    public sealed class OptimizationResultsPage
    {
        public int Total { get; set; }
        public int AllResults { get; set; }
        public OptimizationResultCategoryCounts CategoryCounts { get; set; } =
            new OptimizationResultCategoryCounts();
        public int Page { get; set; }
        public int PageSize { get; set; }
        public bool PreviewOnly { get; set; }
        public DateTime? StartedUtc { get; set; }
        public int TotalProcessed { get; set; }
        public bool ResultsTruncated { get; set; }
        public List<OptimizationScanResult> Records { get; set; }
    }

    // Read-only snapshot for the independent Series and Movie activity pages.
    public sealed class OptimizationProgressSnapshot
    {
        public bool Running { get; set; }
        public bool PreviewOnly { get; set; }
        public bool StopRequested { get; set; }
        public bool StoppedEarly { get; set; }
        public long EstimatedPotentialSavingsBytes { get; set; }
        public int EstimatedFiles { get; set; }
        public int UnknownEstimateFiles { get; set; }
        public int Checked { get; set; }
        public int Total { get; set; }
        public int Queued { get; set; }
        public int IndexerFailures { get; set; }
        public int ReusedIndexerResponses { get; set; }
        public string CurrentTitle { get; set; }
        public DateTime StartedUtc { get; set; }
        public DateTime? EndedUtc { get; set; }
    }

    /// <summary>
    /// Bounded in-process progress. Neither manager can read the other
    /// manager's progress. A stop finishes the current search without
    /// cancelling downloads, deleting files or bypassing import rules.
    /// </summary>
    public static class OptimizationRunControl
    {
        private const int MaximumRecordedTitles = 25000;
        private const int MaximumCandidatesPerTitle = 30;
        private const int MaximumRejectionSamplesPerTitle = 12;
        private const int MaximumRejectionGroupsPerTitle = 15;
        private const int MaximumIndexersPerTitle = 12;

        private sealed class Run
        {
            public Guid Id { get; } = Guid.NewGuid();
            public OptimizationProgressSnapshot Progress { get; } = new OptimizationProgressSnapshot();
            public List<OptimizationScanResult> Results { get; } = new List<OptimizationScanResult>();
            public int ResultsSeen { get; set; }
            public List<(int Number, string Name)> IndexerFailureNames { get; } =
                new List<(int Number, string Name)>();
            public HashSet<string> EstimatedPaths { get; } =
                new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        private static readonly object Gate = new object();
        private static readonly Dictionary<string, Run> Active = new Dictionary<string, Run>();
        private static readonly Dictionary<string, Run> Last = new Dictionary<string, Run>();

        private static void ValidateManager(string manager)
        {
            if (manager != "movie" && manager != "series")
            {
                throw new ArgumentException("Invalid optimization manager", nameof(manager));
            }
        }

        public static Guid Begin(string manager, bool previewOnly = false)
        {
            ValidateManager(manager);

            lock (Gate)
            {
                if (Active.ContainsKey(manager))
                {
                    throw new InvalidOperationException(
                        "An Optimize operation is already running for " + manager);
                }

                var run = new Run();
                run.Progress.Running = true;
                run.Progress.PreviewOnly = previewOnly;
                run.Progress.StartedUtc = DateTime.UtcNow;
                Active.Add(manager, run);
                Last[manager] = run;
                if (previewOnly)
                {
                    OptimizationSearchReportCache.BeginDryRun(manager);
                }

                return run.Id;
            }
        }

        public static void SetTotal(string manager, Guid id, int total)
        {
            lock (Gate)
            {
                if (Active.TryGetValue(manager, out var run) && run.Id == id)
                {
                    run.Progress.Total = Math.Max(0, total);
                }
            }
        }

        public static void Report(string manager, Guid id, int checkedCount, int queued, string title)
        {
            lock (Gate)
            {
                if (Active.TryGetValue(manager, out var run) && run.Id == id)
                {
                    run.Progress.Checked = Math.Clamp(checkedCount, 0, run.Progress.Total);
                    run.Progress.Queued = Math.Max(0, queued);
                    run.Progress.CurrentTitle = title;
                }
            }
        }

        public static void ReportCacheHit(string manager)
        {
            ValidateManager(manager);
            lock (Gate)
            {
                if (Active.TryGetValue(manager, out var run) && !run.Progress.PreviewOnly)
                {
                    run.Progress.ReusedIndexerResponses++;
                }
            }
        }

        public static void ReportIndexerFailure(string manager, string indexerName = null)
        {
            ValidateManager(manager);
            lock (Gate)
            {
                if (Active.TryGetValue(manager, out var run))
                {
                    run.Progress.IndexerFailures++;
                    if (run.IndexerFailureNames.Count >= MaximumRecordedTitles)
                    {
                        run.IndexerFailureNames.RemoveAt(0);
                    }

                    run.IndexerFailureNames.Add((
                        run.Progress.IndexerFailures,
                        string.IsNullOrWhiteSpace(indexerName) ? "Unidentified indexer" : indexerName));
                }
            }
        }

        public static List<string> FailedIndexersSince(string manager, int priorFailureCount)
        {
            ValidateManager(manager);
            lock (Gate)
            {
                if (!Active.TryGetValue(manager, out var run))
                {
                    return new List<string>();
                }

                return run.IndexerFailureNames
                    .Where(failure => failure.Number > priorFailureCount)
                    .Select(failure => failure.Name)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(MaximumIndexersPerTitle)
                    .ToList();
            }
        }

        public static void RecordSearch(
            string manager,
            Guid id,
            string title,
            int eligibleReleases,
            string sampleRelease,
            string status)
        {
            RecordSearch(
                manager,
                id,
                title,
                eligibleReleases,
                sampleRelease,
                status,
                null,
                null,
                0,
                null);
        }

        public static void RecordSearch(
            string manager,
            Guid id,
            string title,
            int eligibleReleases,
            string sampleRelease,
            string status,
            long? currentFileBytes,
            string currentFile,
            int notEligibleReleases,
            IEnumerable<OptimizationReleaseCandidate> candidates,
            string fileIdentity = null,
            IEnumerable<OptimizationRejectedRelease> rejectedReleases = null,
            int failedIndexerRequests = 0,
            IEnumerable<string> failedIndexers = null)
        {
            ValidateManager(manager);
            lock (Gate)
            {
                if (!Active.TryGetValue(manager, out var run) || run.Id != id)
                {
                    return;
                }

                run.ResultsSeen++;

                // No fabricated prediction: use the first ranked eligible
                // release's indexer-advertised size and a registered file size.
                // Count each original path only once (multi-episode files may
                // appear more than once), even when title result storage fills.
                if (run.Progress.PreviewOnly &&
                    !string.IsNullOrWhiteSpace(currentFile) &&
                    currentFileBytes is > 0 &&
                    run.EstimatedPaths.Add(fileIdentity ?? currentFile))
                {
                    var best = candidates?.FirstOrDefault();
                    if (best?.AdvertisedSizeBytes is > 0)
                    {
                        run.Progress.EstimatedFiles++;
                        var reduction = currentFileBytes.Value -
                            best.AdvertisedSizeBytes.Value;
                        if (reduction > 0)
                        {
                            run.Progress.EstimatedPotentialSavingsBytes =
                                run.Progress.EstimatedPotentialSavingsBytes >
                                    long.MaxValue - reduction
                                    ? long.MaxValue
                                    : run.Progress.EstimatedPotentialSavingsBytes + reduction;
                        }
                    }
                    else
                    {
                        run.Progress.UnknownEstimateFiles++;
                    }
                }

                if (run.Results.Count >= MaximumRecordedTitles)
                {
                    return;
                }

                var recorded = run.Progress.PreviewOnly && candidates != null
                    ? candidates.Where(candidate => candidate != null)
                        .Take(MaximumCandidatesPerTitle).Select(candidate => new OptimizationReleaseCandidate
                        {
                            Title = candidate.Title,
                            Indexer = candidate.Indexer,
                            Quality = candidate.Quality,
                            Protocol = candidate.Protocol,
                            AdvertisedSizeBytes = candidate.AdvertisedSizeBytes,
                            CustomFormatScore = candidate.CustomFormatScore
                        }).ToList()
                    : new List<OptimizationReleaseCandidate>();

                var rejected = run.Progress.PreviewOnly
                    ? rejectedReleases?.Where(candidate => candidate != null)
                        .ToList() ?? new List<OptimizationRejectedRelease>()
                    : new List<OptimizationRejectedRelease>();
                var summaries = rejected
                    .GroupBy(candidate => candidate.Code ?? "Other", StringComparer.Ordinal)
                    .OrderByDescending(group => group.Count())
                    .ThenBy(group => group.Key, StringComparer.Ordinal)
                    .Take(MaximumRejectionGroupsPerTitle)
                    .Select(group => new OptimizationRejectionSummary
                    {
                        Code = group.Key,
                        Example = group.FirstOrDefault()?.Reason ?? "Release rejected",
                        Count = group.Count()
                    }).ToList();

                // Show one representative of each rejection reason before
                // filling the bounded list; a rare title mismatch must not
                // be hidden behind twelve identical preferred-size rejects.
                var representative = rejected
                    .GroupBy(candidate => candidate.Code ?? "Other", StringComparer.Ordinal)
                    .Select(group => group.First());
                var samples = representative.Concat(rejected)
                    .Distinct()
                    .Take(MaximumRejectionSamplesPerTitle)
                    .Select(candidate => new OptimizationRejectedRelease
                    {
                        Title = candidate.Title,
                        Indexer = candidate.Indexer,
                        Code = candidate.Code,
                        Reason = candidate.Reason
                    }).ToList();
                var failureNames = failedIndexerRequests > 0
                    ? failedIndexers?.Where(name => !string.IsNullOrWhiteSpace(name))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Take(MaximumIndexersPerTitle).ToList() ?? new List<string>()
                    : new List<string>();
                var failed = failedIndexerRequests > 0 ||
                    string.Equals(status, "Indexer search failed", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(status, "Incomplete: indexer error", StringComparison.OrdinalIgnoreCase);
                var category = failed ? "failed" : eligibleReleases > 0 ? "eligible" : "notEligible";
                string explanation;
                if (failed)
                {
                    var context = failureNames.Count > 0
                        ? " Affected: " + string.Join(", ", failureNames) + "."
                        : string.Empty;
                    explanation = failedIndexerRequests > 0
                        ? $"{failedIndexerRequests} indexer request(s) failed; results for this title may be incomplete." + context
                        : "Search processing failed for this title; inspect application logs.";
                }
                else if (eligibleReleases > 0)
                {
                    explanation = $"{eligibleReleases} release(s) passed the current identity, profile, quality, size and queue checks. " +
                        "Advertised information is not a verified downloaded file.";
                }
                else if (summaries.Count > 0)
                {
                    var mostCommon = summaries[0];
                    explanation = $"No eligible release. Most frequent rejection: {mostCommon.Example} " +
                        $"({mostCommon.Count} report(s)).";
                }
                else if (notEligibleReleases > 0)
                {
                    explanation = "Releases were evaluated but none passed the full Optimize checks; " +
                        "a detailed rejection reason was not available for those reports.";
                }
                else
                {
                    explanation = "No reports mapped to this library title. Indexers may have returned nothing, " +
                        "or release titles/IDs may not have matched; this is not an indexer failure.";
                }

                run.Results.Add(new OptimizationScanResult
                {
                    Title = title,
                    Category = category,
                    Explanation = explanation,
                    FailedIndexerRequests = Math.Max(0, failedIndexerRequests),
                    FailedIndexers = failureNames,
                    RejectionReasons = summaries,
                    RejectedSamples = samples,
                    EligibleReleases = Math.Max(0, eligibleReleases),
                    SampleRelease = sampleRelease,
                    Status = status,
                    CurrentFileBytes = currentFileBytes is > 0 ? currentFileBytes : null,
                    CurrentFile = currentFile,
                    NotEligibleReleases = Math.Max(0, notEligibleReleases),
                    Candidates = recorded,
                    CandidatesTruncated = run.Progress.PreviewOnly && eligibleReleases > recorded.Count
                });
            }
        }

        public static OptimizationResultsPage ReadResults(
            string manager,
            int page,
            int pageSize,
            string category = null)
        {
            ValidateManager(manager);
            if (category != null &&
                category != "eligible" &&
                category != "notEligible" &&
                category != "failed")
            {
                throw new ArgumentException("Unknown Optimize result category", nameof(category));
            }

            page = Math.Clamp(page, 1, 1000000);

            // Settings -> UI permits up to 500 activity rows; server-side
            // paging must honor that request for each independent section.
            pageSize = Math.Clamp(pageSize, 1, 500);
            lock (Gate)
            {
                if (!Last.TryGetValue(manager, out var run))
                {
                    return new OptimizationResultsPage
                    {
                        Page = page,
                        PageSize = pageSize,
                        TotalProcessed = 0,
                        ResultsTruncated = false,
                        Records = new List<OptimizationScanResult>()
                    };
                }

                var counts = new OptimizationResultCategoryCounts
                {
                    Eligible = run.Results.Count(result => result.Category == "eligible"),
                    NotEligible = run.Results.Count(result => result.Category == "notEligible"),
                    Failed = run.Results.Count(result => result.Category == "failed")
                };
                var records = category == null
                    ? run.Results
                    : run.Results.Where(result => result.Category == category).ToList();

                return new OptimizationResultsPage
                {
                    Total = records.Count,
                    AllResults = run.Results.Count,
                    CategoryCounts = counts,
                    Page = page,
                    PageSize = pageSize,
                    PreviewOnly = run.Progress.PreviewOnly,
                    StartedUtc = run.Progress.StartedUtc,
                    TotalProcessed = run.ResultsSeen,
                    ResultsTruncated = run.ResultsSeen > run.Results.Count,
                    Records = records
                        .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue))
                        .Take(pageSize)
                        .ToList()
                };
            }
        }

        public static bool Stop(string manager)
        {
            ValidateManager(manager);

            lock (Gate)
            {
                if (!Active.TryGetValue(manager, out var run))
                {
                    return false;
                }

                run.Progress.StopRequested = true;
                return true;
            }
        }

        public static bool ShouldStop(string manager, Guid id)
        {
            lock (Gate)
            {
                return Active.TryGetValue(manager, out var run) &&
                       run.Id == id && run.Progress.StopRequested;
            }
        }

        public static OptimizationProgressSnapshot Read(string manager)
        {
            ValidateManager(manager);

            lock (Gate)
            {
                if (!Last.TryGetValue(manager, out var run))
                {
                    return null;
                }

                var progress = run.Progress;
                return new OptimizationProgressSnapshot
                {
                    Running = progress.Running,
                    PreviewOnly = progress.PreviewOnly,
                    StopRequested = progress.StopRequested,
                    StoppedEarly = progress.StoppedEarly,
                    EstimatedPotentialSavingsBytes = progress.EstimatedPotentialSavingsBytes,
                    EstimatedFiles = progress.EstimatedFiles,
                    UnknownEstimateFiles = progress.UnknownEstimateFiles,
                    Checked = progress.Checked,
                    Total = progress.Total,
                    Queued = progress.Queued,
                    IndexerFailures = progress.IndexerFailures,
                    ReusedIndexerResponses = progress.ReusedIndexerResponses,
                    CurrentTitle = progress.CurrentTitle,
                    StartedUtc = progress.StartedUtc,
                    EndedUtc = progress.EndedUtc
                };
            }
        }

        public static void End(string manager, Guid id)
        {
            lock (Gate)
            {
                if (Active.TryGetValue(manager, out var run) && run.Id == id)
                {
                    run.Progress.Running = false;
                    run.Progress.StoppedEarly =
                        run.Progress.StopRequested &&
                        run.Progress.Checked < run.Progress.Total;
                    run.Progress.StopRequested = false;
                    run.Progress.EndedUtc = DateTime.UtcNow;
                    if (run.Progress.PreviewOnly)
                    {
                        OptimizationSearchReportCache.CompleteDryRun(manager);
                    }

                    Active.Remove(manager);
                }
            }
        }
    }
}
