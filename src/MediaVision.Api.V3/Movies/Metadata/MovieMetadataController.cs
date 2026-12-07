using System;
using MediaVision.Core.Movies.Metadata;
using MediaVision.Http;
using MediaVision.SignalR;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies.Metadata
{
    [V3ApiController("movie/metadata")]
    public class MovieMetadataController :
        ProviderControllerBase<
            MovieMetadataResource,
            MovieMetadataBulkResource,
            IMovieMetadata,
            MovieMetadataDefinition>
    {
        public static readonly MovieMetadataResourceMapper ResourceMapper = new();
        public static readonly MovieMetadataBulkResourceMapper BulkResourceMapper = new();

        public MovieMetadataController(
            IBroadcastSignalRMessage signalRBroadcaster,
            IMovieMetadataFactory metadataFactory)
            : base(
                signalRBroadcaster,
                metadataFactory,
                "movie/metadata",
                ResourceMapper,
                BulkResourceMapper)
        {
        }

        [NonAction]
        public override ActionResult<MovieMetadataResource> UpdateProvider(
            [FromBody] MovieMetadataBulkResource providerResource)
        {
            throw new NotImplementedException();
        }

        [NonAction]
        public override object DeleteProviders(
            [FromBody] MovieMetadataBulkResource resource)
        {
            throw new NotImplementedException();
        }
    }
}
