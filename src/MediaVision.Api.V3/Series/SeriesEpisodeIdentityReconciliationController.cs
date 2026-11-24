#pragma warning disable SA1117, SA1408, SA1513 // Local presentation of function arguments; semantic validation and tests remain enabled.
using System.Collections.Generic;
using MediaVision.Core.Tv;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Series
{
    public class SeriesEpisodeIdentityRequest
    {
        public int SeriesId { get; set; }
        public int EpisodeId { get; set; }
        public string ImdbEpisodeId { get; set; }
        public string VerificationToken { get; set; }
        public bool Confirm { get; set; }
        public bool Excluded { get; set; }
    }

    public class SeriesEpisodeIdentityFixMatchRequest
    {
        public int SeriesId { get; set; }
        public string ExpectedImdbId { get; set; }
        public string VerifiedImdbId { get; set; }
        public bool Confirm { get; set; }
    }

    public class SeriesEpisodeIdentityBulkRequest
    {
        public bool Confirm { get; set; }
        public bool ForceAll { get; set; }
        public int RunId { get; set; }
    }

    [V3ApiController("series/identity-reconciliation")]
    public class SeriesEpisodeIdentityReconciliationController : Controller
    {
        private readonly ISeriesEpisodeIdentityReconciliationService _reconciliation;
        private readonly ISeriesEpisodeReconciliationBulkService _bulk;

        public SeriesEpisodeIdentityReconciliationController(
            ISeriesEpisodeIdentityReconciliationService reconciliation,
            ISeriesEpisodeReconciliationBulkService bulk)
        {
            _reconciliation = reconciliation;
            _bulk = bulk;
        }

        // Entirely Series-owned and always on v3. Scan is read-only;
        // only an explicitly confirmed bulk apply may change episode IDs.
        [HttpGet("bulk/progress")]
        public SeriesEpisodeReconciliationBulkProgress BulkProgress()
        {
            return _bulk.Progress();
        }

        [HttpGet("bulk/results")]
        public ActionResult<List<SeriesEpisodeReconciliationItem>> BulkResults(
            [FromQuery] int runId,
            [FromQuery] string filter = "exceptions",
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 75)
        {
            if (runId <= 0 || page < 1 || pageSize < 1 || pageSize > 200)
            {
                throw new BadRequestException("Invalid bulk reconciliation result request.");
            }

            try
            {
                return _bulk.Results(runId, filter ?? "exceptions", page, pageSize);
            }
            catch (StaleSeriesEpisodeReconciliationRunException)
            {
                // Preserve the hard run-boundary check, but do not record
                // a routine stale browser GET as an application error.
                return Conflict("Reconciliation scan changed. Refresh current results.");
            }
        }

        [HttpPost("bulk/scan")]
        public SeriesEpisodeReconciliationBulkProgress BulkScan(
            [FromBody] SeriesEpisodeIdentityBulkRequest request)
        {
            RequireBulkConfirmed(request);
            return _bulk.StartScan(request.ForceAll);
        }

        [HttpPost("bulk/stop")]
        public SeriesEpisodeReconciliationBulkProgress BulkStop(
            [FromBody] SeriesEpisodeIdentityBulkRequest request)
        {
            RequireBulkConfirmed(request, true);
            return _bulk.Stop(request.RunId);
        }

        [HttpPost("bulk/resume")]
        public SeriesEpisodeReconciliationBulkProgress BulkResume(
            [FromBody] SeriesEpisodeIdentityBulkRequest request)
        {
            RequireBulkConfirmed(request, true);
            return _bulk.Resume(request.RunId);
        }

        [HttpPost("bulk/retry")]
        public SeriesEpisodeReconciliationBulkProgress BulkRetry(
            [FromBody] SeriesEpisodeIdentityBulkRequest request)
        {
            RequireBulkConfirmed(request, true);
            return _bulk.RetryUnresolved(request.RunId);
        }

        [HttpPost("bulk/apply-verified")]
        public SeriesEpisodeReconciliationBulkProgress BulkApplyVerified(
            [FromBody] SeriesEpisodeIdentityBulkRequest request)
        {
            RequireBulkConfirmed(request, true);
            return _bulk.ApplyAllVerified(request.RunId);
        }

        [HttpGet]
        public List<SeriesEpisodeIdentitySummary> List()
        {
            return _reconciliation.List();
        }

        [HttpGet("preview")]
        public SeriesEpisodeIdentityPreview Preview([FromQuery] int seriesId)
        {
            return _reconciliation.Preview(RequireId(seriesId));
        }

        [HttpGet("history")]
        public List<SeriesEpisodeIdentityHistoryEntry> History([FromQuery] int seriesId)
        {
            return _reconciliation.History(RequireId(seriesId));
        }

        [HttpPost("fix-match")]
        public SeriesEpisodeIdentityFixMatchResult FixMatch(
            [FromBody] SeriesEpisodeIdentityFixMatchRequest request)
        {
            if (request == null || !request.Confirm || request.SeriesId <= 0 ||
                string.IsNullOrWhiteSpace(request.VerifiedImdbId))
            {
                throw new BadRequestException(
                    "Fix Match requires an explicit confirmed IMDb Series selection.");
            }

            return _reconciliation.FixMatch(
                request.SeriesId, request.ExpectedImdbId, request.VerifiedImdbId);
        }

        [HttpPost("apply-verified")]
        public SeriesEpisodeIdentityApplyResult ApplyVerified(
            [FromBody] SeriesEpisodeIdentityRequest request)
        {
            RequireConfirmed(request);
            return _reconciliation.ApplyVerified(request.SeriesId, request.VerificationToken);
        }

        [HttpPost("apply-manual")]
        public SeriesEpisodeIdentityApplyResult ApplyManual(
            [FromBody] SeriesEpisodeIdentityRequest request)
        {
            RequireConfirmed(request);
            if (request.EpisodeId <= 0 ||
                string.IsNullOrWhiteSpace(request.ImdbEpisodeId))
            {
                throw new BadRequestException(
                    "An episode and an IMDb candidate from the current preview are required.");
            }

            return _reconciliation.ApplyManual(
                request.SeriesId, request.EpisodeId, request.ImdbEpisodeId,
                request.VerificationToken);
        }

        [HttpPost("exclude-series")]
        public object ExcludeSeries([FromBody] SeriesEpisodeIdentityRequest request)
        {
            RequireConfirmed(request);
            _reconciliation.ExcludeSeries(request.SeriesId, request.Excluded);
            return new { updated = true, manager = "series" };
        }

        [HttpPost("exclude-episode")]
        public object ExcludeEpisode([FromBody] SeriesEpisodeIdentityRequest request)
        {
            RequireConfirmed(request);
            if (request.EpisodeId <= 0)
            {
                throw new BadRequestException("Episode ID is required.");
            }

            _reconciliation.ExcludeEpisode(request.SeriesId, request.EpisodeId, request.Excluded);
            return new { updated = true, manager = "series" };
        }

        [HttpPost("undo")]
        public object Undo([FromBody] SeriesEpisodeIdentityRequest request)
        {
            RequireConfirmed(request);
            if (request.EpisodeId <= 0)
            {
                throw new BadRequestException("Episode ID is required.");
            }

            _reconciliation.Undo(request.SeriesId, request.EpisodeId);
            return new { undone = true, manager = "series" };
        }

        private static void RequireBulkConfirmed(
            SeriesEpisodeIdentityBulkRequest request, bool requireRunId = false)
        {
            if (request == null || !request.Confirm ||
                requireRunId && request.RunId <= 0)
            {
                throw new BadRequestException(
                    "Explicit confirmed bulk Series reconciliation action is required.");
            }
        }

        private static int RequireId(int id)
        {
            if (id <= 0)
            {
                throw new BadRequestException("Series ID is required.");
            }

            return id;
        }

        private static void RequireConfirmed(SeriesEpisodeIdentityRequest request)
        {
            if (request == null || request.SeriesId <= 0 || !request.Confirm)
            {
                throw new BadRequestException(
                    "An explicit, confirmed Series reconciliation decision is required.");
            }
        }
    }
}
