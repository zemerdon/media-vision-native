#pragma warning disable SA1117, SA1408, SA1513
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NLog;

namespace MediaVision.Core.Tv
{
    // A caller can briefly poll an older scan while the newest run changes.
    // This is an expected optimistic concurrency conflict, not a worker fault.
    public sealed class StaleSeriesEpisodeReconciliationRunException : InvalidOperationException
    {
        public StaleSeriesEpisodeReconciliationRunException()
            : base("Reconciliation results must belong to the current run.")
        {
        }
    }

    public interface ISeriesEpisodeReconciliationBulkService
    {
        SeriesEpisodeReconciliationBulkProgress Progress();
        List<SeriesEpisodeReconciliationItem> Results(int runId, string filter, int page, int pageSize);
        SeriesEpisodeReconciliationBulkProgress StartScan(bool forceAll);
        SeriesEpisodeReconciliationBulkProgress RetryUnresolved(int runId);
        SeriesEpisodeReconciliationBulkProgress Resume(int runId);
        SeriesEpisodeReconciliationBulkProgress Stop(int runId);
        SeriesEpisodeReconciliationBulkProgress ApplyAllVerified(int runId);
    }

    // Single worker, bounded to one Series at a time. Never run on app startup,
    // and never mutate Series episodes during Scan All. Progress is persisted
    // after every Series. A process restart marks the job paused; Resume
    // rechecks only incomplete Series instead of restarting all 897.
    public class SeriesEpisodeReconciliationBulkService : ISeriesEpisodeReconciliationBulkService
    {
        private readonly ISeriesEpisodeIdentityReconciliationService _reconciliation;
        private readonly ISeriesEpisodeReconciliationBulkStore _store;
        private readonly Logger _logger;
        private readonly object _gate = new();
        private Task _worker;

        public SeriesEpisodeReconciliationBulkService(
            ISeriesEpisodeIdentityReconciliationService reconciliation,
            ISeriesEpisodeReconciliationBulkStore store,
            Logger logger)
        {
            _reconciliation = reconciliation;
            _store = store;
            _logger = logger;
            _store.RecoverInterrupted();
        }

        public SeriesEpisodeReconciliationBulkProgress Progress()
        {
            var run = _store.LatestRun();
            return run == null ? new SeriesEpisodeReconciliationBulkProgress() :
                _store.Progress(run.Id);
        }

        public List<SeriesEpisodeReconciliationItem> Results(
            int runId, string filter, int page, int pageSize)
        {
            var latest = _store.LatestRun();
            if (latest == null || runId != latest.Id)
            {
                throw new StaleSeriesEpisodeReconciliationRunException();
            }

            return _store.Results(runId, filter ?? "exceptions", page, pageSize);
        }

        public SeriesEpisodeReconciliationBulkProgress StartScan(bool forceAll)
        {
            lock (_gate)
            {
                EnsureNotRunning();
                var inventory = _reconciliation.List();
                var runId = _store.CreateRun(inventory);
                if (forceAll)
                {
                    // A forced rescan must explicitly include even previously
                    // completed rows. Excluded Series remain excluded by design.
                    _store.QueueCompletedForRescan(runId);
                }

                return StartWorker(runId, "scan");
            }
        }

        public SeriesEpisodeReconciliationBulkProgress RetryUnresolved(int runId)
        {
            lock (_gate)
            {
                EnsureNotRunning();
                var run = RequireLatest(runId);
                if (run.Status == "running")
                {
                    throw new InvalidOperationException("A Series job is already running.");
                }

                _store.RetryUnresolved(runId);
                return StartWorker(runId, "scan");
            }
        }

        public SeriesEpisodeReconciliationBulkProgress Resume(int runId)
        {
            lock (_gate)
            {
                EnsureNotRunning();
                var run = RequireLatest(runId);
                if (run.Status != "paused")
                {
                    throw new InvalidOperationException("Only paused reconciliation can be resumed.");
                }

                return StartWorker(runId, run.Phase);
            }
        }

        public SeriesEpisodeReconciliationBulkProgress Stop(int runId)
        {
            lock (_gate)
            {
                var run = RequireLatest(runId);
                if (run.Status != "running")
                {
                    throw new InvalidOperationException("No running reconciliation job exists.");
                }

                _store.Stop(runId);

                // Stop is cooperative, after the current Series, preserving
                // a complete checkpoint and never interrupting a transaction.
                return _store.Progress(runId);
            }
        }

        public SeriesEpisodeReconciliationBulkProgress ApplyAllVerified(int runId)
        {
            lock (_gate)
            {
                EnsureNotRunning();
                var run = RequireLatest(runId);
                var progress = _store.Progress(runId);
                if (run.Status != "completed" ||
                    run.Phase != "scan" ||
                    progress.PendingSeries > 0 ||
                    progress.ReadyToApplyEpisodes == 0)
                {
                    throw new InvalidOperationException(
                        "Complete Scan All before applying verified mappings; no changes made.");
                }

                return StartWorker(runId, "apply");
            }
        }

        private SeriesEpisodeReconciliationRun RequireLatest(int runId)
        {
            var run = _store.LatestRun();
            if (run == null || run.Id != runId || runId <= 0)
            {
                throw new InvalidOperationException("Reconciliation run is no longer current.");
            }

            return run;
        }

        private void EnsureNotRunning()
        {
            if (_worker != null && !_worker.IsCompleted)
            {
                throw new InvalidOperationException("Another Series reconciliation job is active.");
            }

            if (_store.LatestRun()?.Status == "running")
            {
                throw new InvalidOperationException("Another Series reconciliation job is active.");
            }
        }

        private SeriesEpisodeReconciliationBulkProgress StartWorker(int runId, string phase)
        {
            if (phase is not ("scan" or "apply"))
            {
                throw new InvalidOperationException("Unknown reconciliation phase.");
            }

            _store.Transition(runId, phase, "running");
            _worker = Task.Run(() => Work(runId, phase));
            return _store.Progress(runId);
        }

        private void Work(int runId, string phase)
        {
            try
            {
                if (phase == "scan")
                {
                    foreach (var item in _store.PendingScan(runId))
                    {
                        if (_store.StopRequested(runId))
                        {
                            _store.Transition(runId, phase, "paused");
                            return;
                        }

                        ScanOne(item);
                    }
                }
                else
                {
                    foreach (var item in _store.PendingApply(runId))
                    {
                        if (_store.StopRequested(runId))
                        {
                            _store.Transition(runId, phase, "paused");
                            return;
                        }

                        ApplyOne(item);
                    }
                }

                _store.Transition(runId, phase, "completed");
            }
            catch (Exception exception)
            {
                _logger.Error(exception,
                    "Series identity reconciliation {0} job {1} failed", phase, runId);

                // Durable failure with all previous checkpoints intact.
                _store.Fail(runId, phase, "Unexpected job failure. Resume to retry pending Series.");
            }
        }

        private void ScanOne(SeriesEpisodeReconciliationItem item)
        {
            try
            {
                var preview = _reconciliation.Preview(item.SeriesId);
                item.Verified = preview.Verified;
                item.Review = preview.Review;
                item.Unmatched = preview.Unmatched;
                item.Excluded = preview.Excluded;
                item.Applied = preview.Applied;
                item.LegacyEpisodes = Math.Max(item.LegacyEpisodes, preview.Episodes.Count);
                item.VerificationToken = preview.VerificationToken ?? "";
                item.Reason = preview.Blockers.Count > 0
                    ? string.Join("; ", preview.Blockers)
                    : preview.Review > 0 ? "Some episodes need manual review."
                    : preview.Unmatched > 0 ? "Some episodes have no independently proven IMDb identity." : "";
                item.Reason = Truncate(item.Reason);

                // Exception priority is intentional: even one ambiguous
                // episode must keep the Series visible in Needs attention.
                // Verified IDs within that Series remain eligible for
                // separately confirmed, guarded bulk application.
                item.Status = preview.Blockers.Count > 0 ? "blocked" :
                    preview.Review > 0 ? "review" :
                    preview.Unmatched > 0 ? "unmatched" :
                    preview.Verified > 0 ? "verified" :
                    preview.Excluded > 0 ? "excluded" : "completed";
            }
            catch (Exception exception)
            {
                _logger.Warn(exception,
                    "Bulk reconciliation could not scan Series {0}", item.SeriesId);
                item.Status = "failed";
                item.Reason = "Metadata or local Series scan failed; retry this Series.";
                item.VerificationToken = "";
                item.Verified = 0;
            }

            _store.SaveScan(item);
        }

        private void ApplyOne(SeriesEpisodeReconciliationItem item)
        {
            try
            {
                // Re-fetch IMDb and the local episode inventory. Tokens are
                // content-addressed: a stale source, newly excluded episode,
                // changed file association or changed Series identity fails
                // closed, with NO changes to that Series.
                var preview = _reconciliation.Preview(item.SeriesId);
                if (preview.Blockers.Count > 0 ||
                    string.IsNullOrEmpty(item.VerificationToken) ||
                    !string.Equals(preview.VerificationToken, item.VerificationToken,
                        StringComparison.Ordinal) ||
                    preview.Verified != item.Verified)
                {
                    item.Status = "stale";
                    item.Verified = 0;
                    item.VerificationToken = "";
                    item.Reason =
                        "Source or episode data changed after Scan All. Retry scan before approval.";
                }
                else if (preview.Verified == 0)
                {
                    item.Verified = 0;
                    item.Status = "completed";
                }
                else
                {
                    var applied = _reconciliation.ApplyVerified(
                        item.SeriesId, preview.VerificationToken);
                    item.Applied += applied.Applied;
                    item.Verified = 0;
                    item.VerificationToken = "";
                    item.Status = item.Review > 0 ? "review" :
                        item.Unmatched > 0 ? "unmatched" : "completed";
                    item.Reason = item.Review > 0 || item.Unmatched > 0
                        ? "SxxEyy-matched IDs applied; unresolved slots preserved."
                        : "SxxEyy-matched IMDb episode IDs applied.";
                }
            }
            catch (Exception exception)
            {
                _logger.Warn(exception,
                    "Bulk reconciliation could not safely apply Series {0}", item.SeriesId);
                item.Status = "stale";
                item.Verified = 0;
                item.VerificationToken = "";
                item.Reason = "Apply failed safely; re-scan this Series before retrying.";
            }

            _store.SaveApply(item);
        }

        private static string Truncate(string value) =>
            value?.Length > 1450 ? value.Substring(0, 1450) : value ?? "";
    }
}
