using MediaVision.Api.V3.Profiles.Quality;
using MediaVision.Core.Movies.Qualities;

namespace MediaVision.Api.V3.Movies
{
    // Separate REST contract: Series QualityProfileResource has no language policy.
    public class MovieQualityProfileResource : QualityProfileResource
    {
        public int LanguageId { get; set; } = -1;

        public static MovieQualityProfileResource FromModel(MovieQualityProfile profile)
        {
            var resource = profile.ToResource();

            return new MovieQualityProfileResource
            {
                Id = resource.Id,
                Name = resource.Name,
                UpgradeAllowed = resource.UpgradeAllowed,
                Cutoff = resource.Cutoff,
                Items = resource.Items,
                MinFormatScore = resource.MinFormatScore,
                CutoffFormatScore = resource.CutoffFormatScore,
                MinUpgradeFormatScore = resource.MinUpgradeFormatScore,
                FormatItems = resource.FormatItems,
                LanguageId = profile.LanguageId
            };
        }
    }
}
