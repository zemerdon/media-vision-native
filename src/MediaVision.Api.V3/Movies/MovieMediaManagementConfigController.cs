using System.Linq;
using FluentValidation;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using MediaVision.Core.Movies.MediaManagement;
using MediaVision.Core.Movies.RootFolders;
using MediaVision.Core.Validation;
using MediaVision.Core.Validation.Paths;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("config/movie-media-management")]
    public class MovieMediaManagementConfigController :
        RestController<MovieMediaManagementConfigResource>
    {
        private readonly IMovieMediaManagementConfigService _configService;

        public MovieMediaManagementConfigController(
            IMovieMediaManagementConfigService configService,
            IMovieRootFolderService rootFolderService,
            PathExistsValidator pathExistsValidator,
            FolderChmodValidator folderChmodValidator,
            FolderWritableValidator folderWritableValidator,
            StartupFolderValidator startupFolderValidator,
            SystemFolderValidator systemFolderValidator)
        {
            _configService = configService;

            // Reject undefined Movie rescan values before writing Movie-owned settings.
            SharedValidator.RuleFor(resource => resource.RescanAfterRefresh)
                .IsInEnum();

            SharedValidator.RuleFor(resource => resource.RecycleBinCleanupDays)
                .GreaterThanOrEqualTo(0);

            SharedValidator.RuleFor(resource => resource.MinimumFreeSpaceWhenImporting)
                .GreaterThanOrEqualTo(100);

            SharedValidator.RuleFor(resource => resource.ScriptImportPath)
                .IsValidPath()
                .When(resource => resource.UseScriptImport);

            SharedValidator.RuleFor(resource => resource.ChmodFolder)
                .SetValidator(folderChmodValidator)
                .When(resource =>
                    !string.IsNullOrEmpty(resource.ChmodFolder) &&
                    (OsInfo.IsLinux || OsInfo.IsOsx));

            SharedValidator.RuleFor(resource => resource.RecycleBin)
                .IsValidPath()
                .SetValidator(folderWritableValidator)
                .SetValidator(pathExistsValidator)
                .SetValidator(startupFolderValidator)
                .SetValidator(systemFolderValidator)
                .When(resource => !string.IsNullOrWhiteSpace(resource.RecycleBin));

            SharedValidator.RuleFor(resource => resource.RecycleBin)
                .Custom((path, context) =>
                {
                    if (path.IsNullOrWhiteSpace())
                    {
                        return;
                    }

                    var overlapsMovieRoot = rootFolderService.All().Any(root =>
                        path.PathEquals(root.Path) ||
                        path.IsParentPath(root.Path) ||
                        root.Path.IsParentPath(path));

                    if (overlapsMovieRoot)
                    {
                        context.AddFailure(
                            "Movie recycle bin cannot overlap a Movie root folder.");
                    }
                });
        }

        protected override MovieMediaManagementConfigResource GetResourceById(int id)
        {
            return GetConfig();
        }

        [HttpGet]
        [Produces("application/json")]
        public MovieMediaManagementConfigResource GetConfig()
        {
            return MovieMediaManagementConfigResourceMapper.ToResource(
                _configService.GetConfig());
        }

        [RestPutById]
        public ActionResult<MovieMediaManagementConfigResource> Update(
            [FromBody] MovieMediaManagementConfigResource resource)
        {
            var model = MovieMediaManagementConfigResourceMapper.ToModel(resource);
            _configService.Save(model);

            return Accepted(
                MovieMediaManagementConfigResourceMapper.ToResource(
                    _configService.GetConfig()));
        }
    }
}
