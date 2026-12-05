using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.Tv;
using MediaVision.Http;
using MediaVision.Http.REST;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Series
{
    public class SeriesMetadataOwnershipRequest
    {
        public int SeriesId { get; set; }
        public SeriesMetadataSource TargetSource { get; set; }
        public string ExpectedImdbId { get; set; }
        public int ExpectedTvdbId { get; set; }
        public string ExpectedVerificationToken { get; set; }
        public bool Confirm { get; set; }
    }

    // Each request is bounded so hundreds of selected Series can be scanned in
    // small, cancellable batches without one unbounded HTTP/DB transaction.
    public class SeriesMetadataBulkPreviewRequest
    {
        public List<int> SeriesIds { get; set; }
        public SeriesMetadataSource TargetSource { get; set; }
    }

    public class SeriesMetadataBulkChangeRequest
    {
        public List<int> SeriesIds { get; set; }
        public SeriesMetadataSource TargetSource { get; set; }
    }

    public class SeriesMetadataBulkApplyItem
    {
        public int SeriesId { get; set; }
        public string ExpectedImdbId { get; set; }
        public int ExpectedTvdbId { get; set; }
        public string ExpectedVerificationToken { get; set; }
    }

    public class SeriesMetadataBulkApplyRequest
    {
        public SeriesMetadataSource TargetSource { get; set; }
        public List<SeriesMetadataBulkApplyItem> Items { get; set; }
        public bool Confirm { get; set; }
    }

    public class SeriesMetadataBulkItemResult
    {
        public int SeriesId { get; set; }
        public string Status { get; set; }
        public SeriesMetadataOwnershipPreview Preview { get; set; }
        public string Error { get; set; }
    }

    [V3ApiController("series/metadata-conversion")]
    public class SeriesMetadataOwnershipController : Controller
    {
        private const int MaxBatchSize = 20;

        private readonly ISeriesMetadataOwnershipConversionService _conversion;
        private readonly ISeriesMetadataTitleReviewStore _reviewStore;

        public SeriesMetadataOwnershipController(
            ISeriesMetadataOwnershipConversionService conversion,
            ISeriesMetadataTitleReviewStore reviewStore = null)
        {
            _conversion = conversion;
            _reviewStore = reviewStore;
        }

        private void RecordBulkOutcome(
            SeriesMetadataBulkItemResult result, SeriesMetadataSource target)
        {
            // Persist rejected source conversions BEFORE returning the bulk
            // response. Selection-mode progress remains transient; this
            // review queue survives refresh and application restart.
            if (_reviewStore == null)
            {
                return;
            }

            if (result.Status is "already" or "converted")
            {
                _reviewStore.Resolve(result.SeriesId, target);
            }
            else if (result.Status is "blocked" or "uncertain")
            {
                var reason = result.Preview?.Blockers?.Count > 0 ?
                    string.Join("; ", result.Preview.Blockers) :
                    result.Error ?? "Current identity is not verified.";
                _reviewStore.Record(
                    result.SeriesId,
                    target,
                    result.Status,
                    reason);
            }
        }

        private static void ValidateBatch(IReadOnlyCollection<int> ids, SeriesMetadataSource targetSource)
        {
            if (targetSource != SeriesMetadataSource.Tvdb &&
                targetSource != SeriesMetadataSource.Imdb)
            {
                throw new BadRequestException("Select IMDb or TheTVDB as the target metadata source.");
            }

            if (ids == null || ids.Count < 1 || ids.Count > MaxBatchSize ||
                ids.Any(id => id <= 0) || ids.Distinct().Count() != ids.Count)
            {
                throw new BadRequestException("Select 1 to 20 distinct, valid Series IDs per batch.");
            }
        }

        [HttpPost("bulk/change")]
        public ActionResult<List<SeriesMetadataBulkItemResult>> BulkChange(
            [FromBody] SeriesMetadataBulkChangeRequest request)
        {
            // Selecting the target provider in the Series bulk toolbar is
            // the operator's apply action. Never require another confirmation
            // or expose a preview screen. Verification remains server-side.
            ValidateBatch(request?.SeriesIds, request?.TargetSource ?? (SeriesMetadataSource)(-1));

            var results = new List<SeriesMetadataBulkItemResult>();

            foreach (var id in request.SeriesIds)
            {
                try
                {
                    var preview = _conversion.Preview(id, request.TargetSource);

                    if (preview.CurrentSource == request.TargetSource)
                    {
                        results.Add(new SeriesMetadataBulkItemResult
                        {
                            SeriesId = id,
                            Status = "already"
                        });
                    }
                    else if (!preview.CanConvert || string.IsNullOrWhiteSpace(preview.VerificationToken))
                    {
                        results.Add(new SeriesMetadataBulkItemResult
                        {
                            SeriesId = id,
                            Status = "blocked",
                            Preview = preview,
                            Error = "Provider identity or episode coverage is not verified."
                        });
                    }
                    else
                    {
                        // Existing single-Series route re-previews immediately
                        // before applying, then performs the guarded ownership
                        // CAS. No alternate manager defaults, forced identity,
                        // or episode/media mutations.
                        Convert(new SeriesMetadataOwnershipRequest
                        {
                            SeriesId = id,
                            TargetSource = request.TargetSource,
                            ExpectedImdbId = preview.ImdbId,
                            ExpectedTvdbId = preview.TvdbId,
                            ExpectedVerificationToken = preview.VerificationToken,
                            Confirm = true
                        });

                        results.Add(new SeriesMetadataBulkItemResult
                        {
                            SeriesId = id,
                            Status = "converted"
                        });
                    }
                }
                catch (Exception)
                {
                    results.Add(new SeriesMetadataBulkItemResult
                    {
                        SeriesId = id,
                        Status = "blocked",
                        Error = "Current Series identity could not be verified; no conversion was applied."
                    });
                }

                RecordBulkOutcome(results[^1], request.TargetSource);
            }

            return results;
        }

        [HttpPost("bulk/preview")]
        public ActionResult<List<SeriesMetadataBulkItemResult>> BulkPreview(
            [FromBody] SeriesMetadataBulkPreviewRequest request)
        {
            ValidateBatch(request?.SeriesIds, request?.TargetSource ?? (SeriesMetadataSource)(-1));

            var results = new List<SeriesMetadataBulkItemResult>();

            foreach (var id in request.SeriesIds)
            {
                try
                {
                    var preview = _conversion.Preview(id, request.TargetSource);
                    results.Add(new SeriesMetadataBulkItemResult
                    {
                        SeriesId = id,
                        Status = preview.CurrentSource == request.TargetSource ? "already" :
                                 preview.CanConvert && !string.IsNullOrWhiteSpace(preview.VerificationToken) ? "ready" : "blocked",
                        Preview = preview
                    });
                }
                catch (Exception)
                {
                    results.Add(new SeriesMetadataBulkItemResult
                    {
                        SeriesId = id,
                        Status = "error",
                        Error = "Series identity could not be verified. Retry or inspect this Series individually."
                    });
                }
            }

            return results;
        }

        [HttpPost("bulk/apply")]
        public ActionResult<List<SeriesMetadataBulkItemResult>> BulkApply(
            [FromBody] SeriesMetadataBulkApplyRequest request)
        {
            if (request == null || !request.Confirm)
            {
                throw new BadRequestException("Explicit bulk Series metadata conversion confirmation is required.");
            }

            ValidateBatch(request.Items?.Select(item => item?.SeriesId ?? 0).ToList(),
                          request.TargetSource);

            if (request.Items.Any(item => string.IsNullOrWhiteSpace(item.ExpectedVerificationToken)))
            {
                throw new BadRequestException("Every Series requires its own verified preview token.");
            }

            var results = new List<SeriesMetadataBulkItemResult>();

            foreach (var item in request.Items)
            {
                try
                {
                    // Retain the exact same per-Series provider and identity
                    // verification, optimistic tokens and repository CAS as
                    // the individual conversion route. Never bulk-update
                    // MetadataSource directly or touch episode/media rows.
                    Convert(new SeriesMetadataOwnershipRequest
                    {
                        SeriesId = item.SeriesId,
                        TargetSource = request.TargetSource,
                        ExpectedImdbId = item.ExpectedImdbId,
                        ExpectedTvdbId = item.ExpectedTvdbId,
                        ExpectedVerificationToken = item.ExpectedVerificationToken,
                        Confirm = true
                    });
                    results.Add(new SeriesMetadataBulkItemResult
                    {
                        SeriesId = item.SeriesId,
                        Status = "converted"
                    });
                }
                catch (Exception)
                {
                    results.Add(new SeriesMetadataBulkItemResult
                    {
                        SeriesId = item.SeriesId,
                        Status = "blocked",
                        Error = "Conversion rejected by current identity or episode verification. Preview again."
                    });
                }

                RecordBulkOutcome(results[^1], request.TargetSource);
            }

            return results;
        }

        [HttpGet("preview")]
        public ActionResult<SeriesMetadataOwnershipPreview> Preview([FromQuery] int seriesId,
                                                                    [FromQuery] SeriesMetadataSource targetSource)
        {
            if (seriesId <= 0)
            {
                throw new BadRequestException("A valid Series ID is required.");
            }

            return _conversion.Preview(seriesId, targetSource);
        }

        [HttpPost("apply")]
        public ActionResult<SeriesResource> Convert([FromBody] SeriesMetadataOwnershipRequest request)
        {
            if (request == null || request.SeriesId <= 0 || !request.Confirm)
            {
                throw new BadRequestException("Explicit Series metadata conversion confirmation is required.");
            }

            var preview = _conversion.Preview(request.SeriesId, request.TargetSource);
            if (!preview.CanConvert ||
                preview.ImdbId != request.ExpectedImdbId ||
                preview.TvdbId != request.ExpectedTvdbId ||
                string.IsNullOrWhiteSpace(request.ExpectedVerificationToken) ||
                preview.VerificationToken != request.ExpectedVerificationToken)
            {
                throw new BadRequestException("The selected provider identity or episode coverage is no longer verified.");
            }

            var converted = _conversion.Convert(
                request.SeriesId,
                request.TargetSource,
                request.ExpectedVerificationToken);
            _reviewStore?.Resolve(request.SeriesId, request.TargetSource);
            return converted.ToResource();
        }
    }
}
