using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Api.V3.Profiles.Quality;
using MediaVision.Common.Extensions;
using MediaVision.Core.Movies.CustomFormats;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies
{
    [V3ApiController("movie/qualityprofile")]
    public class MovieQualityProfileController : RestController<MovieQualityProfileResource>
    {
        private readonly IMovieQualityProfileService _profileService;

        public MovieQualityProfileController(
            IMovieQualityProfileService profileService,
            IMovieCustomFormatService formatService)
        {
            _profileService = profileService;

            SharedValidator.RuleFor(resource => resource.Name).NotEmpty();
            SharedValidator.RuleFor(resource => resource.LanguageId)
                .Must(languageId => languageId == -1 || languageId == -2 ||
                    MediaVision.Core.Languages.Language.All.Any(
                        language => language.Id > 0 && language.Id == languageId))
                .WithMessage("Select Any, Original, or a supported Movie language.");

            SharedValidator.RuleFor(resource => resource.MinUpgradeFormatScore).GreaterThanOrEqualTo(1);
            SharedValidator.RuleFor(resource => resource.Cutoff).ValidCutoff();
            SharedValidator.RuleFor(resource => resource.Items)
                .ValidItems(
                    MovieQualityCatalog.DefaultQualityDefinitions.Select(definition => definition.Quality.Id),
                    requireExactCatalogue: true);

            SharedValidator.RuleFor(resource => resource.FormatItems)
                .Must(items =>
                {
                    var all = formatService.All().Select(format => format.Id).ToList();
                    var ids = items?.Select(item => item.Format) ?? Enumerable.Empty<int>();
                    return items != null && all.Except(ids).Empty() && ids.Except(all).Empty();
                })
                .WithMessage("All Movie Custom Formats and no extra ones need to be present inside the Movie Profile.");

            SharedValidator.RuleFor(resource => resource)
                .Custom((profile, context) =>
                {
                    var positiveScoreSum = profile.FormatItems?
                        .Where(item => item.Score > 0)
                        .Sum(item => item.Score) ?? 0;
                    var maxScore = profile.FormatItems?.Any() == true
                        ? profile.FormatItems.Max(item => item.Score)
                        : 0;

                    if (positiveScoreSum < profile.MinFormatScore &&
                        maxScore < profile.MinFormatScore)
                    {
                        context.AddFailure("Minimum Movie Custom Format Score can never be satisfied");
                    }
                });

            SharedValidator.RuleFor(resource => resource)
                .SetValidator(new QualityProfileResourceValidator());
        }

        [RestPostById]
        [Consumes("application/json")]
        public ActionResult<MovieQualityProfileResource> Create([FromBody] MovieQualityProfileResource resource)
        {
            var model = ToMovieModel(resource);
            model = _profileService.Add(model);
            return Created(model.Id);
        }

        [RestDeleteById]
        public void DeleteProfile(int id)
        {
            _profileService.Delete(id);
        }

        [RestPutById]
        [Consumes("application/json")]
        public ActionResult<MovieQualityProfileResource> Update([FromBody] MovieQualityProfileResource resource)
        {
            var model = ToMovieModel(resource);
            _profileService.Update(model);
            return Accepted(model.Id);
        }

        protected override MovieQualityProfileResource GetResourceById(int id)
        {
            return MovieQualityProfileResource.FromModel(_profileService.Get(id));
        }

        [HttpGet]
        [Produces("application/json")]
        public List<MovieQualityProfileResource> GetAll()
        {
            return _profileService.All()
                .Select(MovieQualityProfileResource.FromModel)
                .ToList();
        }

        private static MovieQualityProfile ToMovieModel(MovieQualityProfileResource resource)
        {
            // The shared Series resource mapper casts quality IDs through
            // Series Quality.All, which rejects Movie-only IDs 23-31 and
            // silently mislabels Movie IDs 20-22. Never use it for Movies.
            return new MovieQualityProfile
            {
                Id = resource.Id,
                Name = resource.Name,
                UpgradeAllowed = resource.UpgradeAllowed,
                Cutoff = resource.Cutoff,
                Items = resource.Items.ConvertAll(ToMovieQualityItem),
                MinFormatScore = resource.MinFormatScore,
                CutoffFormatScore = resource.CutoffFormatScore,
                MinUpgradeFormatScore = resource.MinUpgradeFormatScore,
                FormatItems = resource.FormatItems.ConvertAll(format => format.ToModel()),
                LanguageId = resource.LanguageId
            };
        }

        private static QualityProfileQualityItem ToMovieQualityItem(QualityProfileQualityItemResource resource)
        {
            return new QualityProfileQualityItem
            {
                Id = resource.Id,
                Name = resource.Name,
                Quality = resource.Quality == null
                    ? null
                    : MovieQualityCatalog.FindById(resource.Quality.Id),
                Items = resource.Items.ConvertAll(ToMovieQualityItem),
                Allowed = resource.Allowed,
                MinSize = resource.MinSize,
                MaxSize = resource.MaxSize,
                PreferredSize = resource.PreferredSize
            };
        }
    }
}
