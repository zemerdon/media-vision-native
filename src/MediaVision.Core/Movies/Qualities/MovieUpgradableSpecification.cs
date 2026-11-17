using System.Collections.Generic;
using MediaVision.Common.Extensions;
using MediaVision.Core.CustomFormats;
using MediaVision.Core.DecisionEngine;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Qualities;
using NLog;

namespace MediaVision.Core.Movies.Qualities
{
    public interface IMovieUpgradableSpecification
    {
        UpgradeableRejectReason IsUpgradable(
            QualityProfile profile,
            QualityModel currentQuality,
            List<CustomFormat> currentCustomFormats,
            QualityModel newQuality,
            List<CustomFormat> newCustomFormats);
    }

    public class MovieUpgradableSpecification : IMovieUpgradableSpecification
    {
        private readonly IMovieQualityConfigService _qualityConfigService;
        private readonly Logger _logger;

        public MovieUpgradableSpecification(
            IMovieQualityConfigService qualityConfigService,
            Logger logger)
        {
            _qualityConfigService = qualityConfigService;
            _logger = logger;
        }

        public UpgradeableRejectReason IsUpgradable(
            QualityProfile profile,
            QualityModel currentQuality,
            List<CustomFormat> currentCustomFormats,
            QualityModel newQuality,
            List<CustomFormat> newCustomFormats)
        {
            var qualityComparer = new QualityModelComparer(profile);
            var qualityCompare = qualityComparer.Compare(newQuality?.Quality, currentQuality.Quality);
            var downloadPropersAndRepacks = _qualityConfigService.GetConfig().DownloadPropersAndRepacks;

            // The quality cutoff does not override an explicitly disabled
            // Movie upgrade policy. Radarr checks this permission in its
            // separate UpgradeAllowedSpecification before quality ranking.
            if (qualityCompare > 0 && !profile.UpgradeAllowed)
            {
                return UpgradeableRejectReason.UpgradesNotAllowed;
            }

            if (qualityCompare > 0 && QualityCutoffNotMet(profile, currentQuality, newQuality))
            {
                return UpgradeableRejectReason.None;
            }

            if (qualityCompare < 0)
            {
                return UpgradeableRejectReason.BetterQuality;
            }

            var qualityRevisionCompare = newQuality?.Revision.CompareTo(currentQuality.Revision);

            if (downloadPropersAndRepacks != ProperDownloadTypes.DoNotPrefer &&
                qualityRevisionCompare > 0)
            {
                return UpgradeableRejectReason.None;
            }

            if (!profile.UpgradeAllowed)
            {
                return UpgradeableRejectReason.UpgradesNotAllowed;
            }

            if (downloadPropersAndRepacks != ProperDownloadTypes.DoNotPrefer &&
                qualityRevisionCompare < 0)
            {
                return UpgradeableRejectReason.BetterRevision;
            }

            if (qualityCompare > 0)
            {
                return UpgradeableRejectReason.QualityCutoff;
            }

            var currentFormatScore = profile.CalculateCustomFormatScore(currentCustomFormats);
            var newFormatScore = profile.CalculateCustomFormatScore(newCustomFormats);

            if (newFormatScore <= currentFormatScore)
            {
                return UpgradeableRejectReason.CustomFormatScore;
            }

            if (currentFormatScore >= profile.CutoffFormatScore)
            {
                return UpgradeableRejectReason.CustomFormatCutoff;
            }

            if (newFormatScore < currentFormatScore + profile.MinUpgradeFormatScore)
            {
                return UpgradeableRejectReason.MinCustomFormatScore;
            }

            _logger.Debug(
                "Movie custom formats improve from [{0}] ({1}) to [{2}] ({3})",
                currentCustomFormats.ConcatToString(),
                currentFormatScore,
                newCustomFormats.ConcatToString(),
                newFormatScore);

            return UpgradeableRejectReason.None;
        }

        private static bool QualityCutoffNotMet(
            QualityProfile profile,
            QualityModel currentQuality,
            QualityModel newQuality)
        {
            var cutoff = profile.UpgradeAllowed
                ? profile.Cutoff
                : profile.FirststAllowedQuality().Id;
            var cutoffCompare = new QualityModelComparer(profile)
                .Compare(currentQuality.Quality.Id, cutoff);

            if (cutoffCompare < 0)
            {
                return true;
            }

            return newQuality != null &&
                   currentQuality.Quality == newQuality.Quality &&
                   newQuality.Revision.CompareTo(currentQuality.Revision) > 0;
        }
    }
}
