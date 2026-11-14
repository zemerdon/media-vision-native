using MediaVision.Core.Profiles.Qualities;

namespace MediaVision.Core.Movies.Qualities
{
    public class MovieQualityProfile : QualityProfile
    {
        // Movie-only setting. -1 = Any, -2 = Original, positive = a language ID.
        // Existing profiles default to Any; Series profiles have no such field.
        public int LanguageId { get; set; } = -1;
    }
}
