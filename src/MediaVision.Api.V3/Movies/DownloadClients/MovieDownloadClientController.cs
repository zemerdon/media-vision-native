using FluentValidation;
using MediaVision.Core.Download;
using MediaVision.Core.Movies.DownloadClients;
using MediaVision.Http;
using MediaVision.SignalR;

namespace MediaVision.Api.V3.Movies.DownloadClients
{
    [V3ApiController("movie/downloadclient")]
    public class MovieDownloadClientController :
        ProviderControllerBase<MovieDownloadClientResource, MovieDownloadClientBulkResource, IMovieDownloadClient, MovieDownloadClientDefinition>
    {
        protected override bool IsSupportedProvider(string implementation)
        {
            return MediaVision.Core.Download.DownloadClientFactory.IsSupportedImplementation(implementation);
        }

        public static readonly MovieDownloadClientResourceMapper ResourceMapper = new();
        public static readonly MovieDownloadClientBulkResourceMapper BulkResourceMapper = new();

        public MovieDownloadClientController(
            IBroadcastSignalRMessage signalRBroadcaster,
            IMovieDownloadClientFactory downloadClientFactory)
            : base(signalRBroadcaster, downloadClientFactory, "movie/downloadclient", ResourceMapper, BulkResourceMapper)
        {
            SharedValidator.RuleFor(resource => resource.Priority).InclusiveBetween(1, 50);
        }
    }
}
