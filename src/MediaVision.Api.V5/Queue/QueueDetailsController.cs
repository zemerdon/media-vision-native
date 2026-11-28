using MediaVision.Common.Extensions;
using MediaVision.Core.Datastore.Events;
using MediaVision.Core.Download.Pending;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Queue;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.SignalR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V5.Queue
{
    [V5ApiController("queue/details")]
    public class QueueDetailsController : RestControllerWithSignalR<QueueResource, MediaVision.Core.Queue.Queue>,
                               IHandle<QueueUpdatedEvent>, IHandle<PendingReleasesUpdatedEvent>
    {
        private readonly IQueueService _queueService;
        private readonly IPendingReleaseService _pendingReleaseService;

        public QueueDetailsController(IBroadcastSignalRMessage broadcastSignalRMessage, IQueueService queueService, IPendingReleaseService pendingReleaseService)
            : base(broadcastSignalRMessage)
        {
            _queueService = queueService;
            _pendingReleaseService = pendingReleaseService;
        }

        [NonAction]
        public override Results<Ok<QueueResource>, NotFound> GetResourceByIdWithErrorHandler(int id)
        {
            return base.GetResourceByIdWithErrorHandler(id);
        }

        protected override QueueResource GetResourceById(int id)
        {
            throw new NotImplementedException();
        }

        [HttpGet]
        [Produces("application/json")]
        public Ok<List<QueueResource>> GetQueue(int? seriesId, [FromQuery]List<int> episodeIds, [FromQuery] QueueSubresource[]? includeSubresources = null)
        {
            var queue = _queueService.GetQueue();
            var pending = _pendingReleaseService.GetPendingQueue();
            var fullQueue = queue.Concat(pending);
            var includeSeries = includeSubresources.Contains(QueueSubresource.Series);
            var includeEpisodes = includeSubresources.Contains(QueueSubresource.Episodes);

            if (seriesId.HasValue)
            {
                return TypedResults.Ok(fullQueue.Where(q => q.Series?.Id == seriesId).ToResource(includeSeries, includeEpisodes));
            }

            if (episodeIds.Any())
            {
                return TypedResults.Ok(fullQueue.Where(q => q.Episodes.Any() &&
                                            episodeIds.IntersectBy(e => e, q.Episodes, e => e.Id, null).Any())
                    .ToResource(includeSeries, includeEpisodes));
            }

            return TypedResults.Ok(fullQueue.ToResource(includeSeries, includeEpisodes));
        }

        [NonAction]
        public void Handle(QueueUpdatedEvent message)
        {
            BroadcastResourceChange(ModelAction.Sync);
        }

        [NonAction]
        public void Handle(PendingReleasesUpdatedEvent message)
        {
            BroadcastResourceChange(ModelAction.Sync);
        }
    }
}
