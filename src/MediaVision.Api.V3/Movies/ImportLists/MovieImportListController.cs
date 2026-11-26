using System.Linq;
using FluentValidation;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Movies.ImportLists;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Movies.RootFolders;
using MediaVision.Http;
using MediaVision.SignalR;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies.ImportLists
{
    [V3ApiController("movie/importlist")]
    public class MovieImportListController :
        ProviderControllerBase<
            MovieImportListResource,
            MovieImportListBulkResource,
            IMovieImportList,
            MovieImportListDefinition>
    {
        protected override bool IsSupportedProvider(string implementation)
        {
            return false;
        }

        public static readonly MovieImportListResourceMapper ResourceMapper =
            new();
        public static readonly MovieImportListBulkResourceMapper BulkResourceMapper =
            new();

        private readonly IManageCommandQueue _commandQueue;

        public MovieImportListController(
            IBroadcastSignalRMessage signalRBroadcaster,
            IMovieImportListFactory importListFactory,
            IMovieRootFolderService rootFolderService,
            IMovieQualityProfileService qualityProfileService,
            IManageCommandQueue commandQueue)
            : base(
                signalRBroadcaster,
                importListFactory,
                "movie/importlist",
                ResourceMapper,
                BulkResourceMapper)
        {
            _commandQueue = commandQueue;

            SharedValidator.RuleFor(resource => resource.RootFolderId)
                .GreaterThan(0)
                .Must(id =>
                    rootFolderService.All()
                        .Any(root => root.Id == id))
                .WithMessage(
                    "A valid Movie root folder is required");

            SharedValidator.RuleFor(resource => resource.QualityProfileId)
                .GreaterThan(0)
                .Must(qualityProfileService.Exists)
                .WithMessage(
                    "A valid Movie quality profile is required");
        }

        [HttpPost("{id:int}/sync")]
        [Produces("application/json")]
        public object Sync([FromRoute] int id)
        {
            _commandQueue.Push(new MovieImportListSyncCommand(id));
            return new { };
        }
    }
}
