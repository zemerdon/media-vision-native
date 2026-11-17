using System.Collections.Generic;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Profiles.Languages
{
    public class LanguageProfileResource : RestResource
    {
        public string Name { get; set; }
        public bool UpgradeAllowed { get; set; }
        public MediaVision.Core.Languages.Language Cutoff { get; set; }
        public List<LanguageProfileItemResource> Languages { get; set; }
    }

    public class LanguageProfileItemResource : RestResource
    {
        public MediaVision.Core.Languages.Language Language { get; set; }
        public bool Allowed { get; set; }
    }
}
