using MediaVision.Core.LibraryOptimization;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.LibraryOptimization
{
    // The route, not a user-submitted Manager property, owns the domain.
    public class LibraryOptimizerProfileResource : RestResource
    {
        public string Name { get; set; }
        public int Preset { get; set; }
        public bool Enabled { get; set; }
        public int Mode { get; set; }
        public int TargetResolution { get; set; }
        public int MinimumSavingsPercent { get; set; }
        public bool PreserveHdr { get; set; }
        public bool RequireEnglishAudio { get; set; }
        public string TargetCodec { get; set; }
        public bool RequireValidatedPictureQuality { get; set; }
        public bool RequireHumanApprovalForReplacement { get; set; }
        public bool AllowAutomatedDownloads { get; set; }
        public int PreferredAudio { get; set; }
        public int UncertainResults { get; set; }

        public static LibraryOptimizerProfileResource FromModel(LibraryOptimizerProfile source)
        {
            return new LibraryOptimizerProfileResource
            {
                Id = source.Id,
                Name = source.Name,
                Preset = (int)source.Preset,
                Enabled = source.Enabled,
                Mode = (int)source.Mode,
                TargetResolution = (int)source.TargetResolution,
                MinimumSavingsPercent = source.MinimumSavingsPercent,
                PreserveHdr = source.PreserveHdr,
                RequireEnglishAudio = source.RequireEnglishAudio,
                TargetCodec = source.TargetCodec,
                RequireValidatedPictureQuality = source.RequireValidatedPictureQuality,
                RequireHumanApprovalForReplacement = source.RequireHumanApprovalForReplacement,
                AllowAutomatedDownloads = source.AllowAutomatedDownloads,
                PreferredAudio = (int)source.PreferredAudio,
                UncertainResults = (int)source.UncertainResults
            };
        }

        public T ToModel<T>()
            where T : LibraryOptimizerProfile, new()
        {
            return new T
            {
                Id = Id,
                Name = Name,
                Preset = (OptimizerPreset)Preset,
                Enabled = Enabled,
                Mode = (OptimizerMode)Mode,
                TargetResolution = (OptimizerResolution)TargetResolution,
                MinimumSavingsPercent = MinimumSavingsPercent,
                PreserveHdr = PreserveHdr,
                RequireEnglishAudio = RequireEnglishAudio,
                TargetCodec = TargetCodec,
                RequireValidatedPictureQuality = RequireValidatedPictureQuality,
                RequireHumanApprovalForReplacement = RequireHumanApprovalForReplacement,
                AllowAutomatedDownloads = AllowAutomatedDownloads,
                PreferredAudio = (OptimizerAudioPreference)PreferredAudio,
                UncertainResults = (OptimizerUnknownEvidencePolicy)UncertainResults
            };
        }
    }
}
