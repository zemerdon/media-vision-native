using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.LibraryOptimization
{
    // Presentation can reuse controls, but every operational profile/job belongs to one manager.
    public enum OptimizerManager
    {
        Series,
        Movies
    }

    public enum OptimizerMode
    {
        AuditOnly,
        ValidateInIsolation,
        ReplaceAfterApproval
    }

    public enum OptimizerPreset
    {
        PreserveQuality,
        Balanced,
        MaximumSavings,
        Custom
    }

    public enum OptimizerAudioPreference
    {
        StereoFirst,
        SurroundFirst,
        PreserveOriginalChannels
    }

    public enum OptimizerUnknownEvidencePolicy
    {
        QueueForReview,
        SkipAutomatically
    }

    public enum OptimizerResolution
    {
        PreserveOrUpgrade = 0,
        SD = 480,
        HD720 = 720,
        FullHD1080 = 1080,
        UHD2160 = 2160
    }

    public enum OptimizerDecision
    {
        Rejected,
        AwaitingValidation,
        ReadyForApproval
    }

    // This model is not the normal Series/Movie quality profile.
    // Each domain must persist independent copies; no global mutable instance.
    public class LibraryOptimizerProfile : ModelBase
    {
        public OptimizerManager Manager { get; set; }
        public string Name { get; set; } = "Preserve Quality";
        public OptimizerPreset Preset { get; set; } = OptimizerPreset.PreserveQuality;
        public bool Enabled { get; set; }
        public OptimizerMode Mode { get; set; } = OptimizerMode.AuditOnly;
        public OptimizerResolution TargetResolution { get; set; } = OptimizerResolution.PreserveOrUpgrade;
        public int MinimumSavingsPercent { get; set; } = 10;
        public bool PreserveHdr { get; set; } = true;
        public bool RequireEnglishAudio { get; set; } = true;
        public string TargetCodec { get; set; } = "hevc";
        public bool RequireValidatedPictureQuality { get; set; } = true;
        public bool RequireHumanApprovalForReplacement { get; set; } = true;
        public bool AllowAutomatedDownloads { get; set; }
        public OptimizerAudioPreference PreferredAudio { get; set; } = OptimizerAudioPreference.StereoFirst;
        public OptimizerUnknownEvidencePolicy UncertainResults { get; set; } = OptimizerUnknownEvidencePolicy.SkipAutomatically;

        // Stereo -> 5.1 -> 7.1 is the default. Other users can select a
        // different ordering without changing the safety rules.
        public static int AudioPreference(int channelCount)
        {
            return AudioPreference(channelCount, OptimizerAudioPreference.StereoFirst);
        }

        public static int AudioPreference(int channelCount, OptimizerAudioPreference preference, int originalChannels = 0)
        {
            if (preference == OptimizerAudioPreference.PreserveOriginalChannels &&
                originalChannels > 0 && channelCount == originalChannels)
            {
                return 0;
            }

            return preference switch
            {
                OptimizerAudioPreference.SurroundFirst => channelCount switch
                {
                    6 => 0,
                    8 => 1,
                    2 => 2,
                    _ => 3
                },
                _ => channelCount switch
                {
                    2 => 0,
                    6 => 1,
                    8 => 2,
                    _ => 3
                }
            };
        }

        public static LibraryOptimizerProfile FromPreset(OptimizerManager manager, OptimizerPreset preset)
        {
            var profile = new LibraryOptimizerProfile { Manager = manager, Preset = preset };

            switch (preset)
            {
                case OptimizerPreset.PreserveQuality:
                    profile.Name = "Preserve Quality";
                    break;
                case OptimizerPreset.Balanced:
                    profile.Name = "Balanced";
                    profile.TargetResolution = OptimizerResolution.FullHD1080;
                    profile.MinimumSavingsPercent = 20;
                    break;
                case OptimizerPreset.MaximumSavings:
                    profile.Name = "Maximum Savings";
                    profile.TargetResolution = OptimizerResolution.HD720;
                    profile.MinimumSavingsPercent = 35;

                    // HDR remains protected unless the user explicitly changes it.
                    break;
                case OptimizerPreset.Custom:
                    profile.Name = "Custom";
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(preset));
            }

            return profile;
        }

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(Name))
            {
                throw new ArgumentException("Profile name is required");
            }

            if (MinimumSavingsPercent < 0 || MinimumSavingsPercent > 95)
            {
                throw new ArgumentOutOfRangeException(nameof(MinimumSavingsPercent));
            }

            if (string.IsNullOrWhiteSpace(TargetCodec) ||
                !new[] { "hevc", "av1", "h264" }.Contains(TargetCodec, StringComparer.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Unsupported target codec");
            }

            if (!Enum.IsDefined(typeof(OptimizerManager), Manager) ||
                !Enum.IsDefined(typeof(OptimizerMode), Mode) ||
                !Enum.IsDefined(typeof(OptimizerResolution), TargetResolution) ||
                !Enum.IsDefined(typeof(OptimizerAudioPreference), PreferredAudio) ||
                !Enum.IsDefined(typeof(OptimizerUnknownEvidencePolicy), UncertainResults) ||
                !Enum.IsDefined(typeof(OptimizerPreset), Preset))
            {
                throw new ArgumentException("Invalid optimizer profile enumeration");
            }

            // Explicitly fail closed: no hidden unattended replacement mode.
            if (Mode == OptimizerMode.ReplaceAfterApproval && !RequireHumanApprovalForReplacement)
            {
                throw new ArgumentException("Replacement approval cannot be disabled");
            }
        }
    }

    public sealed class LibraryOptimizerCandidate
    {
        public OptimizerManager Manager { get; set; }
        public string LocalMediaIdentity { get; set; }
        public string SourcePath { get; set; }
        public long OriginalBytes { get; set; }
        public long CandidateBytes { get; set; }
        public int OriginalWidth { get; set; }
        public int OriginalHeight { get; set; }
        public int CandidateWidth { get; set; }
        public int CandidateHeight { get; set; }
        public string CandidateCodec { get; set; }
        public bool OriginalHdr { get; set; }
        public bool CandidateHdr { get; set; }
        public bool ExcludedRelease { get; set; }
        public bool HasBadSourceTag { get; set; }
        public bool KnownEditionMismatch { get; set; }
        public bool KnownIdentityMismatch { get; set; }
        public bool? IdentityVerified { get; set; }
        public bool? EnglishAudioVerified { get; set; }
        public bool? EditionVerified { get; set; }
        public bool? HdrFormatVerified { get; set; }
        public bool? PictureQualityVerified { get; set; }
        public bool? PlaybackVerified { get; set; }
        public bool? ActualFileVerified { get; set; }
        public bool? SourceUnchangedVerified { get; set; }
        public bool? StagingIsolatedVerified { get; set; }
        public int? VerifiedEnglishAudioChannels { get; set; }
    }

    public sealed class LibraryOptimizerAssessment
    {
        public OptimizerDecision Decision { get; set; }
        public double SavingsPercent { get; set; }
        public List<string> Reasons { get; set; } = new List<string>();
        public bool DownloadAuthorized => false;
        public bool ReplacementAuthorized => false;
    }

    public static class LibraryOptimizerEvaluator
    {
        // Deliberately independent from search/download/import services.
        // "ReadyForApproval" still never authorizes an actual import or replacement.
        public static LibraryOptimizerAssessment Evaluate(
            LibraryOptimizerProfile profile,
            LibraryOptimizerCandidate candidate)
        {
            if (profile == null || candidate == null)
            {
                throw new ArgumentNullException(profile == null ? nameof(profile) : nameof(candidate));
            }

            profile.Validate();
            var result = new LibraryOptimizerAssessment();

            if (profile.Manager != candidate.Manager)
            {
                result.Reasons.Add("MANAGER_ISOLATION_MISMATCH");
            }

            if (string.IsNullOrWhiteSpace(candidate.LocalMediaIdentity) ||
                string.IsNullOrWhiteSpace(candidate.SourcePath))
            {
                result.Reasons.Add("MISSING_PERMANENT_LOCAL_IDENTITY");
            }

            if (candidate.OriginalBytes <= 0 || candidate.CandidateBytes <= 0 ||
                candidate.CandidateBytes >= candidate.OriginalBytes)
            {
                result.Reasons.Add("INVALID_OR_NON_SAVING_FILE_SIZE");
            }
            else
            {
                result.SavingsPercent = 100.0 *
                    (candidate.OriginalBytes - candidate.CandidateBytes) / candidate.OriginalBytes;
                if (result.SavingsPercent + 0.0000001 < profile.MinimumSavingsPercent)
                {
                    result.Reasons.Add("SAVINGS_BELOW_PROFILE_MINIMUM");
                }
            }

            if (candidate.OriginalWidth <= 0 || candidate.OriginalHeight <= 0 ||
                candidate.CandidateWidth <= 0 || candidate.CandidateHeight <= 0)
            {
                result.Reasons.Add("VIDEO_DIMENSIONS_UNKNOWN");
            }
            else
            {
                var oldTier = ResolutionTier(candidate.OriginalWidth, candidate.OriginalHeight);
                var newTier = ResolutionTier(candidate.CandidateWidth, candidate.CandidateHeight);

                if (profile.TargetResolution == OptimizerResolution.PreserveOrUpgrade)
                {
                    if (newTier < oldTier ||
                        candidate.CandidateWidth < candidate.OriginalWidth ||
                        candidate.CandidateHeight < candidate.OriginalHeight)
                    {
                        result.Reasons.Add("UNAPPROVED_RESOLUTION_DOWNGRADE");
                    }
                }
                else if ((int)profile.TargetResolution != newTier)
                {
                    result.Reasons.Add("NOT_PROFILE_TARGET_RESOLUTION");
                }
            }

            if (!string.Equals(
                    profile.TargetCodec,
                    candidate.CandidateCodec,
                    StringComparison.OrdinalIgnoreCase))
            {
                result.Reasons.Add("UNEXPECTED_CANDIDATE_CODEC");
            }

            if (profile.PreserveHdr && candidate.OriginalHdr && !candidate.CandidateHdr)
            {
                result.Reasons.Add("HDR_DOWNGRADE");
            }

            if (candidate.ExcludedRelease)
            {
                result.Reasons.Add("EXCLUDED_RELEASE");
            }

            if (candidate.HasBadSourceTag)
            {
                result.Reasons.Add("UNACCEPTABLE_SOURCE");
            }

            if (candidate.KnownEditionMismatch || candidate.EditionVerified == false)
            {
                result.Reasons.Add("EDITION_MISMATCH");
            }

            if (candidate.KnownIdentityMismatch || candidate.IdentityVerified == false)
            {
                result.Reasons.Add("IDENTITY_MISMATCH");
            }

            if (profile.RequireEnglishAudio && candidate.EnglishAudioVerified == false)
            {
                result.Reasons.Add("NO_ENGLISH_AUDIO");
            }

            if (profile.RequireValidatedPictureQuality &&
                candidate.PictureQualityVerified == false)
            {
                result.Reasons.Add("PICTURE_QUALITY_FAILED");
            }

            if (candidate.PlaybackVerified == false)
            {
                result.Reasons.Add("PLAYBACK_FAILED");
            }

            if (candidate.HdrFormatVerified == false && candidate.OriginalHdr && profile.PreserveHdr)
            {
                result.Reasons.Add("HDR_FORMAT_INCOMPATIBLE");
            }

            if (candidate.SourceUnchangedVerified == false ||
                candidate.ActualFileVerified == false ||
                candidate.StagingIsolatedVerified == false)
            {
                result.Reasons.Add("VALIDATION_INTEGRITY_FAILED");
            }

            if (result.Reasons.Count > 0)
            {
                result.Decision = OptimizerDecision.Rejected;
                return result;
            }

            var fullyVerified =
                candidate.IdentityVerified == true &&
                candidate.EditionVerified == true &&
                (!profile.RequireEnglishAudio || candidate.EnglishAudioVerified == true) &&
                (!profile.RequireValidatedPictureQuality || candidate.PictureQualityVerified == true) &&
                (!profile.PreserveHdr || candidate.HdrFormatVerified == true) &&
                candidate.PlaybackVerified == true &&
                candidate.ActualFileVerified == true &&
                candidate.SourceUnchangedVerified == true &&
                candidate.StagingIsolatedVerified == true;

            result.Decision = fullyVerified
                ? OptimizerDecision.ReadyForApproval
                : OptimizerDecision.AwaitingValidation;

            if (!fullyVerified)
            {
                result.Reasons.Add("REQUIRES_AUTOMATED_FILE_VERIFICATION");
            }

            return result;
        }

        private static int ResolutionTier(int width, int height)
        {
            if (width >= 3500 || height >= 1800)
            {
                return 2160;
            }

            if (width >= 1700 || height >= 950)
            {
                return 1080;
            }

            if (width >= 1150 || height >= 650)
            {
                return 720;
            }

            return 480;
        }
    }
}
