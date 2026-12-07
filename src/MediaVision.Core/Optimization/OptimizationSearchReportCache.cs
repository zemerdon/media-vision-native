using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Optimization
{
    /// <summary>
    /// Volatile, bounded indexer response cache populated ONLY by an explicit
    /// Dry Run. A subsequent Optimize can avoid duplicate network fetches but
    /// MUST independently re-evaluate each release under current profiles,
    /// file state and normal import rules. Neither manager can see the other.
    /// No remote responses or secrets are persisted to disk.
    /// </summary>
    public static class OptimizationSearchReportCache
    {
        public static readonly TimeSpan Freshness = TimeSpan.FromMinutes(15);
        private const int MaximumEntriesPerManager = 20000;
        private const int MaximumReportsPerManager = 80000;
        private const int MaximumReportsPerItem = 80;
        private sealed class Entry
        {
            public DateTime CreatedUtc { get; set; }
            public IList<ReleaseInfo> Reports { get; set; }
        }

        private static readonly object Gate = new object();
        private static readonly Dictionary<string, Entry> Movies = new Dictionary<string, Entry>();
        private static readonly Dictionary<string, Entry> Series = new Dictionary<string, Entry>();
        private static int _movieReportCount;
        private static int _seriesReportCount;
        private static DateTime? _movieDryRunCompletedUtc;
        private static DateTime? _seriesDryRunCompletedUtc;

        private static Dictionary<string, Entry> GetManager(string manager)
        {
            return manager switch
            {
                "movie" => Movies,
                "series" => Series,
                _ => throw new ArgumentException("Invalid optimizer manager", nameof(manager))
            };
        }

        public static void BeginDryRun(string manager)
        {
            lock (Gate)
            {
                GetManager(manager).Clear();
                if (manager == "movie")
                {
                    _movieReportCount = 0;
                    _movieDryRunCompletedUtc = null;
                }
                else
                {
                    _seriesReportCount = 0;
                    _seriesDryRunCompletedUtc = null;
                }
            }
        }

        public static void CompleteDryRun(string manager)
        {
            lock (Gate)
            {
                GetManager(manager);
                if (manager == "movie")
                {
                    _movieDryRunCompletedUtc = DateTime.UtcNow;
                }
                else
                {
                    _seriesDryRunCompletedUtc = DateTime.UtcNow;
                }
            }
        }

        // No filenames, credentials or indexer URLs stored in cache keys.
        public static string Fingerprint(params string[] parts)
        {
            return Convert.ToHexString(SHA256.HashData(
                Encoding.UTF8.GetBytes(string.Join("\u001f", parts))));
        }

        public static bool TryGet(string manager, string fingerprint, out IList<ReleaseInfo> reports)
        {
            lock (Gate)
            {
                var items = GetManager(manager);
                if (items.TryGetValue(fingerprint, out var entry))
                {
                    var completedUtc = manager == "movie" ? _movieDryRunCompletedUtc : _seriesDryRunCompletedUtc;
                    if (DateTime.UtcNow - (completedUtc ?? entry.CreatedUtc) <= Freshness)
                    {
                        reports = entry.Reports.ToList();
                        return true;
                    }

                    items.Remove(fingerprint);
                }

                reports = null;
                return false;
            }
        }

        public static void Store(string manager, string fingerprint, IList<ReleaseInfo> reports)
        {
            if (reports == null || reports.Count > MaximumReportsPerItem)
            {
                return;
            }

            lock (Gate)
            {
                var items = GetManager(manager);
                var existingCount = items.TryGetValue(fingerprint, out var previous)
                    ? previous.Reports.Count
                    : 0;
                var totalReports = manager == "movie" ? _movieReportCount : _seriesReportCount;

                // Keep the earliest inspected titles; Optimize walks the
                // same sorted library first, so a large Dry Run still helps.
                if ((items.Count >= MaximumEntriesPerManager && previous == null) ||
                    totalReports - existingCount + reports.Count > MaximumReportsPerManager)
                {
                    return;
                }

                items[fingerprint] = new Entry
                {
                    CreatedUtc = DateTime.UtcNow,
                    Reports = reports.ToList()
                };
                if (manager == "movie")
                {
                    _movieReportCount = totalReports - existingCount + reports.Count;
                }
                else
                {
                    _seriesReportCount = totalReports - existingCount + reports.Count;
                }
            }
        }

        public static void Clear()
        {
            lock (Gate)
            {
                Movies.Clear();
                Series.Clear();
                _movieReportCount = 0;
                _seriesReportCount = 0;
                _movieDryRunCompletedUtc = null;
                _seriesDryRunCompletedUtc = null;
            }
        }
    }
}
