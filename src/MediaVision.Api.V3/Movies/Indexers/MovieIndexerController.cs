using System;
using System.Linq;
using FluentValidation;
using MediaVision.Api.V3.Indexers;
using MediaVision.Core.Indexers;
using MediaVision.Core.Movies.DownloadClients;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Http;
using MediaVision.SignalR;

namespace MediaVision.Api.V3.Movies.Indexers
{
    [V3ApiController("movie/indexer")]
    public class MovieIndexerController : ProviderControllerBase<MovieIndexerResource, MovieIndexerBulkResource, IMovieIndexer, MovieIndexerDefinition>
    {
        public static readonly MovieIndexerResourceMapper ResourceMapper = new();
        public static readonly MovieIndexerBulkResourceMapper BulkResourceMapper = new();

        private readonly IMovieIndexerFactory _movieIndexerFactory;

        public MovieIndexerController(
            IBroadcastSignalRMessage signalRBroadcaster,
            IMovieIndexerFactory movieIndexerFactory,
            IMovieDownloadClientFactory movieDownloadClientFactory)
            : base(signalRBroadcaster, movieIndexerFactory, "movie/indexer", ResourceMapper, BulkResourceMapper)
        {
            _movieIndexerFactory = movieIndexerFactory;
            SharedValidator.RuleFor(resource => resource.Priority).InclusiveBetween(1, 50);
            SharedValidator.RuleFor(resource => resource.DownloadClientId)
                           .Must((resource, clientId) =>
                           {
                               if (clientId == 0)
                               {
                                   return true;
                               }

                               if (clientId < 0)
                               {
                                   return false;
                               }

                               // Resolve the authoritative Movie definition. Never accept
                               // a user-supplied Protocol value or read Series state.
                               var indexer = resource.Id > 0
                                   ? movieIndexerFactory.Find(resource.Id)
                                   : movieIndexerFactory.GetDefaultDefinitions()
                                       .FirstOrDefault(item => item.Implementation == resource.Implementation);

                               // Persisted Movie indexer protocol is derived, not stored.
                               // Resolve it from the registered Movie provider before
                               // validating a selected client. Reject implementation swaps.
                               if (indexer == null ||
                                   !string.Equals(indexer.Implementation, resource.Implementation, StringComparison.OrdinalIgnoreCase))
                               {
                                   return false;
                               }

                               movieIndexerFactory.SetProviderCharacteristics(indexer);

                               return MovieIndexerDownloadClientPolicy.IsCompatible(
                                   indexer, movieDownloadClientFactory.Find(clientId));
                           })
                           .WithMessage("Choose an enabled Movie download client using the same protocol as this Movie indexer");
        }

        protected override MovieIndexerDefinition FindExistingForIdempotentCreate(MovieIndexerResource resource)
        {
            return ProwlarrIndexerSyncAdoption.FindMatch(resource, _movieIndexerFactory.All());
        }

        protected override MovieIndexerDefinition FindExistingForIdempotentUpdate(int routeId, MovieIndexerResource resource)
        {
            return ProwlarrIndexerSyncAdoption.FindUpdateMatch(routeId, resource, _movieIndexerFactory.All());
        }
    }
}
