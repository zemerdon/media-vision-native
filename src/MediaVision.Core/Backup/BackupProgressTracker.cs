#pragma warning disable SA1503, SA1513, SA1515, SA1519, SA1117, SA1107, SA1502, CA5389
using System;
using System.Collections.Generic;

namespace MediaVision.Core.Backup
{
    // Read-only, bounded activity data. Never publishes on-disk paths,
    // credentials, archive contents or individual sensitive filenames.
    public static class BackupProgressTracker
    {
        private static readonly object Sync = new();
        private static readonly List<string> Activity = new();
        private static string _operation = "idle";
        private static string _state = "idle";
        private static string _phase = "No backup or restore running";
        private static string _step = "";
        private static long _processed;
        private static long _total;
        private static DateTime _updated = DateTime.UtcNow;

        public static void Start(string operation, string phase)
        {
            lock (Sync)
            {
                _operation = operation;
                _state = "running";
                _phase = phase;
                _step = "";
                _processed = 0;
                _total = 0;
                Activity.Clear();
                Log(phase);
            }
        }

        public static void Step(string phase)
        {
            lock (Sync)
            {
                if (_state != "running") return;
                _phase = phase;
                _processed = 0;
                _total = 0;
                Log(phase);
            }
        }

        public static void Report(string phase, long processed, long total)
        {
            lock (Sync)
            {
                if (_state != "running") return;
                if (_step != phase)
                {
                    _step = phase;
                    Log(phase);
                }
                _phase = phase;
                _processed = Math.Max(0, processed);
                _total = Math.Max(0, total);
                _updated = DateTime.UtcNow;
            }
        }

        public static void Finish(string summary)
        {
            lock (Sync)
            {
                _phase = summary;
                _state = "completed";
                _processed = _total;
                Log(summary);
            }
        }

        public static void Fail()
        {
            lock (Sync)
            {
                _phase = "Operation failed; consult the application error.";
                _state = "failed";
                Log(_phase);
            }
        }

        private static void Log(string message)
        {
            if (Activity.Count >= 50) Activity.RemoveAt(0);
            Activity.Add(message);
            _updated = DateTime.UtcNow;
        }

        public static object Snapshot()
        {
            lock (Sync)
            {
                return new
                {
                    operation = _operation,
                    state = _state,
                    phase = _phase,
                    processedBytes = _processed,
                    totalBytes = _total,
                    percent = _total > 0
                        ? (int?)Math.Min(100, (long)((decimal)_processed * 100 / _total))
                        : null,
                    updatedUtc = _updated,
                    activity = Activity.ToArray()
                };
            }
        }
    }
}
