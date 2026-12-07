using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.Configuration;
using MediaVision.Core.CustomFormats;
using MediaVision.Core.Download;
using MediaVision.Core.Optimization;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Qualities;
using NLog;

namespace MediaVision.Core.MediaFiles.EpisodeImport.Specifications
{
    public class UpgradeSpecification : IImportDecisionEngineSpecification
    {
        private readonly IConfigService _configService;
        private readonly ICustomFormatCalculationService _formatService;
        private readonly Logger _logger;
        private readonly IQualityDefinitionService _qualityDefinitions;

        public UpgradeSpecification(IConfigService configService,
                                    ICustomFormatCalculationService formatService,
                                    Logger logger,
                                    IQualityDefinitionService qualityDefinitions = null)
        {
            _configService = configService;
            _formatService = formatService;
            _logger = logger;
            _qualityDefinitions = qualityDefinitions;
        }

        public ImportSpecDecision IsSatisfiedBy(LocalEpisode localEpisode, DownloadClientItem downloadClientItem)
        {
            if (localEpisode.OptimizationMinimumSavingsPercent.HasValue &&
                (localEpisode.Episodes?.Count != 1 ||
                 localEpisode.Episodes[0].EpisodeFileId <= 0))
            {
                return ImportSpecDecision.Reject(
                    ImportRejectionReason.NotQualityUpgrade,
                    "Optimize import needs exactly one existing single-episode file to verify replacement savings");
            }

            var downloadPropersAndRepacks = _configService.DownloadPropersAndRepacks;
            var qualityProfile = localEpisode.Series.QualityProfile.Value;
            var qualityComparer = new QualityModelComparer(qualityProfile);

            foreach (var episode in localEpisode.Episodes.Where(e => e.EpisodeFileId > 0))
            {
                var episodeFile = episode.EpisodeFile.Value;

                if (episodeFile == null)
                {
                    _logger.Trace("Unable to get episode file details from the DB. EpisodeId: {0} EpisodeFileId: {1}", episode.Id, episode.EpisodeFileId);
                    continue;
                }

                var qualityCompare = qualityComparer.Compare(localEpisode.Quality.Quality, episodeFile.Quality.Quality);

                if (qualityCompare < 0)
                {
                    _logger.Debug("This file isn't a quality upgrade for all episodes. Existing quality: {0}. New Quality {1}. Skipping {2}", episodeFile.Quality.Quality, localEpisode.Quality.Quality, localEpisode.Path);
                    return ImportSpecDecision.Reject(ImportRejectionReason.NotQualityUpgrade, "Not an upgrade for existing episode file(s). Existing quality: {0}. New Quality {1}.", episodeFile.Quality.Quality, localEpisode.Quality.Quality);
                }

                // Same quality, propers/repacks are preferred and it is not a revision update. Reject revision downgrade.

                if (qualityCompare == 0 &&
                    downloadPropersAndRepacks != ProperDownloadTypes.DoNotPrefer &&
                    localEpisode.Quality.Revision.CompareTo(episodeFile.Quality.Revision) < 0)
                {
                    _logger.Debug("This file isn't a quality revision upgrade for all episodes. Skipping {0}", localEpisode.Path);
                    return ImportSpecDecision.Reject(ImportRejectionReason.NotRevisionUpgrade, "Not a quality revision upgrade for existing episode file(s)");
                }

                var currentFormats = _formatService.ParseCustomFormat(episodeFile);
                var currentFormatScore = qualityProfile.CalculateCustomFormatScore(currentFormats);
                var newFormats = localEpisode.CustomFormats;
                var newFormatScore = localEpisode.CustomFormatScore;
                var newFormatsBeforeRename = localEpisode.OriginalFileNameCustomFormats;
                var newFormatScoreBeforeRename = localEpisode.OriginalFileNameCustomFormatScore;

                if (qualityCompare == 0 && newFormatScore < currentFormatScore)
                {
                    _logger.Debug("New item's custom formats [{0}] ({1}) do not improve on [{2}] ({3}), skipping",
                        newFormats != null ? newFormats.ConcatToString() : "",
                        newFormatScore,
                        currentFormats != null ? currentFormats.ConcatToString() : "",
                        currentFormatScore);

                    if (newFormatScoreBeforeRename > currentFormatScore)
                    {
                        return ImportSpecDecision.Reject(ImportRejectionReason.NotCustomFormatUpgradeAfterRename,
                            "Not a Custom Format upgrade for existing episode file(s). AfterRename: [{0}] ({1}) do not improve on Existing: [{2}] ({3}) even though BeforeRename: [{4}] ({5}) did.",
                            newFormats != null ? newFormats.ConcatToString() : "",
                            newFormatScore,
                            currentFormats != null ? currentFormats.ConcatToString() : "",
                            currentFormatScore,
                            newFormatsBeforeRename != null ? newFormatsBeforeRename.ConcatToString() : "",
                            newFormatScoreBeforeRename);
                    }

                    return ImportSpecDecision.Reject(ImportRejectionReason.NotCustomFormatUpgrade,
                        "Not a Custom Format upgrade for existing episode file(s). New: [{0}] ({1}) do not improve on Existing: [{2}] ({3})",
                        newFormats != null ? newFormats.ConcatToString() : "",
                        newFormatScore,
                        currentFormats != null ? currentFormats.ConcatToString() : "",
                        currentFormatScore);
                }

                // A better revision or custom format does NOT remove the
                // contractual size-saving verification on Optimize grabs.
                if (localEpisode.OptimizationMinimumSavingsPercent is int minimumSavingsPercent &&
                    !IsSafeOptimizationImport(
                        localEpisode,
                        episodeFile,
                        qualityProfile,
                        currentFormatScore,
                        newFormatScore,
                        minimumSavingsPercent))
                {
                    return ImportSpecDecision.Reject(
                        ImportRejectionReason.NotQualityUpgrade,
                        "The downloaded Series file did not satisfy the original Optimize percentage, profile sizes and single-episode replacement safety checks");
                }

                _logger.Debug("New item's custom formats [{0}] ({1}) improve on [{2}] ({3}), accepting",
                    newFormats != null ? newFormats.ConcatToString() : "",
                    newFormatScore,
                    currentFormats != null ? currentFormats.ConcatToString() : "",
                    currentFormatScore);
            }

            return ImportSpecDecision.Accept();
        }

        private bool IsSafeOptimizationImport(
            LocalEpisode localEpisode,
            EpisodeFile existingFile,
            QualityProfile profile,
            int existingFormatScore,
            int candidateFormatScore,
            int minimumSavingsPercent)
        {
            if (_qualityDefinitions == null ||
                !SizeOptimizationPolicy.IsValidPercentage(minimumSavingsPercent) ||
                profile?.Items == null ||
                localEpisode.Episodes?.Count != 1 ||
                existingFile.Episodes?.Value?.Count != 1 ||
                existingFile.Size <= 0 ||
                localEpisode.Size <= 0 ||
                localEpisode.Quality?.Quality == null)
            {
                return false;
            }

            var episode = localEpisode.Episodes[0];
            if (episode.EpisodeFileId != existingFile.Id)
            {
                return false;
            }

            var runtime = episode.Runtime > 0 ? episode.Runtime : localEpisode.Series?.Runtime ?? 0;
            if (runtime <= 0)
            {
                return false;
            }

            var quality = localEpisode.Quality.Quality;
            var profileItem = profile.Items
                .Where(group => group != null)
                .SelectMany(group => group.Quality == null
                    ? group.Items ?? new System.Collections.Generic.List<QualityProfileQualityItem>()
                    : new System.Collections.Generic.List<QualityProfileQualityItem> { group })
                .FirstOrDefault(item => item.Quality?.Id == quality.Id);
            if (profileItem?.Allowed != true)
            {
                return false;
            }

            var definition = _qualityDefinitions.Get(quality);
            return definition != null &&
                   SizeOptimizationPolicy.CanReplace(
                       profile,
                       existingFile.Quality,
                       localEpisode.Quality,
                       existingFile.Size,
                       localEpisode.Size,
                       runtime,
                       profileItem.MinSize ?? definition.MinSize,
                       profileItem.PreferredSize ?? definition.PreferredSize,
                       profileItem.MaxSize ?? definition.MaxSize,
                       existingFormatScore,
                       candidateFormatScore,
                       minimumSavingsPercent);
        }
    }
}
