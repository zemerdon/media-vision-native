using System.Linq;
using MediaVision.Core.Configuration;
using MediaVision.Core.CustomFormats;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Optimization;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Qualities;
using NLog;

namespace MediaVision.Core.DecisionEngine.Specifications
{
    public class UpgradeDiskSpecification : IDownloadDecisionEngineSpecification
    {
        private readonly UpgradableSpecification _upgradableSpecification;
        private readonly IConfigService _configService;
        private readonly ICustomFormatCalculationService _formatService;
        private readonly Logger _logger;
        private readonly IQualityDefinitionService _qualityDefinitions;

        public UpgradeDiskSpecification(UpgradableSpecification upgradableSpecification,
                                        IConfigService configService,
                                        ICustomFormatCalculationService formatService,
                                        Logger logger,
                                        IQualityDefinitionService qualityDefinitions = null)
        {
            _configService = configService;
            _upgradableSpecification = upgradableSpecification;
            _formatService = formatService;
            _logger = logger;
            _qualityDefinitions = qualityDefinitions;
        }

        public SpecificationPriority Priority => SpecificationPriority.Default;
        public RejectionType Type => RejectionType.Permanent;

        public virtual DownloadSpecDecision IsSatisfiedBy(RemoteEpisode subject, ReleaseDecisionInformation information)
        {
            var qualityProfile = subject.Series.QualityProfile.Value;

            // This is a single-episode size replacement, never a season-pack
            // upgrade. An unusually parsed full-season report can otherwise
            // enter the ordinary season-pack acceptance branch below.
            if (subject.OptimizationMinimumSavingsPercent.HasValue &&
                (subject.ParsedEpisodeInfo?.FullSeason != false ||
                 subject.Episodes?.Count != 1))
            {
                return DownloadSpecDecision.Reject(
                    DownloadRejectionReason.DiskNotUpgrade,
                    "Optimize requires one mapped episode and a non-season-pack release");
            }

            if (subject.ParsedEpisodeInfo.FullSeason)
            {
                var totalEpisodesInPack = subject.Episodes.Count;

                if (totalEpisodesInPack == 0)
                {
                    // Should not happen, but good to guard against it.
                    return DownloadSpecDecision.Accept();
                }

                // Count missing episodes as upgradable
                var missingEpisodesCount = subject.Episodes.Count(c => c.EpisodeFileId == 0);
                var upgradedCount = missingEpisodesCount;
                _logger.Debug("{0} episodes are missing from disk and are considered upgradable.", upgradedCount);

                // Filter for episodes that already exist on disk to check for quality upgrades
                var existingEpisodeFiles = subject.Episodes.Where(c => c.EpisodeFileId != 0)
                                                           .Select(c => c.EpisodeFile.Value)
                                                           .ToList();

                // If all episodes in the pack are missing, accept it immediately.
                if (!existingEpisodeFiles.Any())
                {
                    _logger.Debug("All episodes in season pack are missing, accepting.");
                    return DownloadSpecDecision.Accept();
                }

                // Check if any of the existing files can also be upgraded
                foreach (var file in existingEpisodeFiles)
                {
                    _logger.Debug("Comparing file quality with report. Existing file is {0}.", file.Quality);

                    if (!_upgradableSpecification.CutoffNotMet(qualityProfile,
                            file.Quality,
                            _formatService.ParseCustomFormat(file),
                            subject.ParsedEpisodeInfo.Quality))
                    {
                        _logger.Debug("Cutoff already met for existing file, not an upgrade.");
                        continue;
                    }

                    var customFormats = _formatService.ParseCustomFormat(file);

                    var upgradeableRejectReason = _upgradableSpecification.IsUpgradable(qualityProfile,
                        file.Quality,
                        customFormats,
                        subject.ParsedEpisodeInfo.Quality,
                        subject.CustomFormats);

                    if (upgradeableRejectReason == UpgradeableRejectReason.None)
                    {
                        _logger.Debug("Existing episode is upgradable.");
                        upgradedCount++;
                    }
                }

                var seasonPackUpgrade = _configService.SeasonPackUpgrade;
                var seasonPackUpgradeThreshold = _configService.SeasonPackUpgradeThreshold;
                _logger.Debug("Total upgradable episodes: {0} out of {1}. Season import setting: {2}, Threshold: {3}%", upgradedCount, totalEpisodesInPack, seasonPackUpgrade, seasonPackUpgradeThreshold);
                var upgradablePercentage = (double)upgradedCount / totalEpisodesInPack * 100;
                if (seasonPackUpgrade == SeasonPackUpgradeType.Any)
                {
                    if (upgradedCount > 0)
                    {
                        return DownloadSpecDecision.Accept();
                    }
                }
                else
                {
                    var threshold = seasonPackUpgrade == SeasonPackUpgradeType.All
                        ? 100.0
                        : _configService.SeasonPackUpgradeThreshold;
                    if (upgradablePercentage >= threshold)
                    {
                        return DownloadSpecDecision.Accept();
                    }
                }

                return DownloadSpecDecision.Reject(DownloadRejectionReason.DiskNotUpgrade, $"Season pack does not meet the upgrade criteria. Upgradable: {upgradedCount}/{totalEpisodesInPack} ({upgradablePercentage:0.##}%), Mode: {seasonPackUpgrade}, Threshold: {seasonPackUpgradeThreshold}%");
            }

            foreach (var file in subject.Episodes.Where(c => c.EpisodeFileId != 0).Select(c => c.EpisodeFile.Value))
            {
                var decision = CheckUpgradeSpecification(file, qualityProfile, subject);
                if (decision != null)
                {
                    return decision;
                }
            }

            return DownloadSpecDecision.Accept();
        }

        private bool IsSizeOptimizationAllowed(
            EpisodeFile file,
            QualityProfile profile,
            RemoteEpisode candidate)
        {
            if (candidate.OptimizationMinimumSavingsPercent is not int minimumSavings ||
                !SizeOptimizationPolicy.IsValidPercentage(minimumSavings) ||
                _qualityDefinitions == null ||
                file?.Quality?.Quality == null ||
                candidate.ParsedEpisodeInfo?.Quality?.Quality == null ||
                candidate.Release == null ||
                candidate.ParsedEpisodeInfo.FullSeason ||
                candidate.Episodes?.Count != 1 ||
                candidate.Episodes[0].EpisodeFileId != file.Id ||
                file.Episodes?.Value?.Count != 1)
            {
                // Do not replace a shared multi-episode file with a single
                // episode: other episodes would otherwise lose coverage.
                return false;
            }

            var quality = candidate.ParsedEpisodeInfo.Quality.Quality;
            var item = profile.Items
                .Where(group => group != null)
                .SelectMany(group => group.Quality == null
                    ? group.Items ?? new System.Collections.Generic.List<QualityProfileQualityItem>()
                    : new System.Collections.Generic.List<QualityProfileQualityItem> { group })
                .FirstOrDefault(value => value.Quality?.Id == quality.Id);

            if (item?.Allowed != true)
            {
                return false;
            }

            var definition = _qualityDefinitions.Get(quality);
            if (definition == null)
            {
                return false;
            }

            var runtime = candidate.Episodes[0].Runtime > 0
                ? candidate.Episodes[0].Runtime : candidate.Series.Runtime;
            if (runtime <= 0)
            {
                return false;
            }

            var existingFormats = _formatService.ParseCustomFormat(file);
            var currentScore = profile.CalculateCustomFormatScore(existingFormats);
            var candidateScore = profile.CalculateCustomFormatScore(candidate.CustomFormats);

            return SizeOptimizationPolicy.CanReplace(
                profile,
                file.Quality,
                candidate.ParsedEpisodeInfo.Quality,
                file.Size,
                candidate.Release.Size,
                runtime,
                item.MinSize ?? definition.MinSize,
                item.PreferredSize ?? definition.PreferredSize,
                item.MaxSize ?? definition.MaxSize,
                currentScore,
                candidateScore,
                minimumSavings);
        }

        private DownloadSpecDecision CheckUpgradeSpecification(MediaVision.Core.MediaFiles.EpisodeFile file, MediaVision.Core.Profiles.Qualities.QualityProfile qualityProfile, RemoteEpisode subject)
        {
            if (file == null)
            {
                _logger.Debug("File is no longer available, skipping this file.");
                return null;
            }

            _logger.Debug("Comparing file quality with report. Existing file is {0}.", file.Quality);

            // During Optimize, passing the ordinary upgrade policy is not
            // enough. Only an approved same-quality size saving may be
            // grabbed. Enforce this before ordinary RSS cutoff checks.
            if (subject.OptimizationMinimumSavingsPercent.HasValue)
            {
                return IsSizeOptimizationAllowed(file, qualityProfile, subject)
                    ? null
                    : DownloadSpecDecision.Reject(
                        DownloadRejectionReason.DiskNotUpgrade,
                        "Episode release does not satisfy the approved Optimize size-saving policy");
            }

            if (!_upgradableSpecification.CutoffNotMet(qualityProfile,
                    file.Quality,
                    _formatService.ParseCustomFormat(file),
                    subject.ParsedEpisodeInfo.Quality))
            {
                _logger.Debug("Cutoff already met, rejecting.");
                var cutoff = qualityProfile.UpgradeAllowed ? qualityProfile.Cutoff : qualityProfile.FirststAllowedQuality().Id;
                var qualityCutoff = qualityProfile.Items[qualityProfile.GetIndex(cutoff).Index];
                return DownloadSpecDecision.Reject(DownloadRejectionReason.DiskCutoffMet, "Existing file meets cutoff: {0}", qualityCutoff);
            }

            var customFormats = _formatService.ParseCustomFormat(file);
            var upgradeableRejectReason = _upgradableSpecification.IsUpgradable(qualityProfile,
                file.Quality,
                customFormats,
                subject.ParsedEpisodeInfo.Quality,
                subject.CustomFormats);

            switch (upgradeableRejectReason)
            {
                case UpgradeableRejectReason.None:
                    return null;

                case UpgradeableRejectReason.BetterQuality:
                    return DownloadSpecDecision.Reject(DownloadRejectionReason.DiskHigherPreference, "Existing file on disk is of equal or higher preference: {0}", file.Quality);

                case UpgradeableRejectReason.BetterRevision:
                    return DownloadSpecDecision.Reject(DownloadRejectionReason.DiskHigherRevision, "Existing file on disk is of equal or higher revision: {0}", file.Quality.Revision);

                case UpgradeableRejectReason.QualityCutoff:
                    return DownloadSpecDecision.Reject(DownloadRejectionReason.DiskCutoffMet, "Existing file on disk meets quality cutoff: {0}", qualityProfile.Items[qualityProfile.GetIndex(qualityProfile.Cutoff).Index]);

                case UpgradeableRejectReason.CustomFormatCutoff:
                    return DownloadSpecDecision.Reject(DownloadRejectionReason.DiskCustomFormatCutoffMet, "Existing file on disk meets Custom Format cutoff: {0}", qualityProfile.CutoffFormatScore);

                case UpgradeableRejectReason.CustomFormatScore:
                    return DownloadSpecDecision.Reject(DownloadRejectionReason.DiskCustomFormatScore, "Existing file on disk has a equal or higher Custom Format score: {0}", qualityProfile.CalculateCustomFormatScore(customFormats));

                case UpgradeableRejectReason.MinCustomFormatScore:
                    return DownloadSpecDecision.Reject(DownloadRejectionReason.DiskCustomFormatScoreIncrement, "Existing file on disk has Custom Format score within Custom Format score increment: {0}", qualityProfile.MinUpgradeFormatScore);

                case UpgradeableRejectReason.UpgradesNotAllowed:
                    return DownloadSpecDecision.Reject(DownloadRejectionReason.DiskUpgradesNotAllowed, "Existing file on disk and Quality Profile '{0}' does not allow upgrades", qualityProfile.Name);
            }

            return null;
        }
    }
}
