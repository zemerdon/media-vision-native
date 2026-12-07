using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Qualities;
using MediaVision.Core.Tv;
using NLog;

namespace MediaVision.Core.DecisionEngine.Specifications
{
    public class AcceptableSizeSpecification : IDownloadDecisionEngineSpecification
    {
        private readonly IEpisodeService _episodeService;
        private readonly IQualityDefinitionService _qualityDefinitions;
        private readonly Logger _logger;

        public AcceptableSizeSpecification(IEpisodeService episodeService, IQualityDefinitionService qualityDefinitions, Logger logger)
        {
            _episodeService = episodeService;
            _qualityDefinitions = qualityDefinitions;
            _logger = logger;
        }

        public SpecificationPriority Priority => SpecificationPriority.Default;
        public RejectionType Type => RejectionType.Permanent;

        public DownloadSpecDecision IsSatisfiedBy(RemoteEpisode subject, ReleaseDecisionInformation information)
        {
            _logger.Debug("Beginning size check for: {0}", subject);

            var quality = subject.ParsedEpisodeInfo.Quality.Quality;

            // Specials and unknown-size releases must not bypass Series
            // quality-size policy. The importer will independently recheck
            // the actual file size immediately before an automatic upgrade.
            var seriesRuntime = subject.Series.Runtime;

            if (seriesRuntime == 0 && subject.Series.Seasons?.Any(s => s.SeasonNumber > 0) == true && subject.Episodes?.Any() == true)
            {
                var firstSeasonNumber = subject.Series.Seasons.Where(s => s.SeasonNumber > 0).Min(s => s.SeasonNumber);
                var pilotEpisode = _episodeService.GetEpisodesBySeason(subject.Series.Id, firstSeasonNumber).FirstOrDefault();

                if (pilotEpisode != null && subject.Episodes.First().SeasonNumber == pilotEpisode.SeasonNumber)
                {
                    // If the first episode has an air date use it, otherwise use the release's publish date because like runtime it may not have updated yet.
                    var gracePeriodEnd = (pilotEpisode.AirDateUtc ?? subject.Release.PublishDate).AddHours(24);

                    // If episodes don't have an air date that is okay, otherwise make sure it's within 24 hours of the first episode airing.
                    if (subject.Episodes.All(e => !e.AirDateUtc.HasValue || e.AirDateUtc.Value.Before(gracePeriodEnd)))
                    {
                        _logger.Debug("Series runtime is 0, but all episodes in release aired within 24 hours of first episode in season, defaulting runtime to 45 minutes");
                        seriesRuntime = 45;
                    }
                }
            }

            var result = SeriesQualitySizePolicy.Check(
                subject.Series,
                subject.Episodes,
                quality,
                subject.Release.Size,
                seriesRuntime,
                _qualityDefinitions);

            if (result.Accepted)
            {
                _logger.Debug("Item: {0}, meets Series size constraints", subject);
                return DownloadSpecDecision.Accept();
            }

            var reason = result.Reason switch
            {
                SeriesQualitySizePolicy.Failure.BelowMinimum => DownloadRejectionReason.BelowMinimumSize,
                SeriesQualitySizePolicy.Failure.AboveMaximum => DownloadRejectionReason.AboveMaximumSize,
                SeriesQualitySizePolicy.Failure.UnknownRuntime => DownloadRejectionReason.UnknownRuntime,
                _ => DownloadRejectionReason.Unknown
            };

            _logger.Debug("Rejecting Series release {0}: {1}", subject, result.Message);
            return DownloadSpecDecision.Reject(reason, result.Message);
        }
    }
}
