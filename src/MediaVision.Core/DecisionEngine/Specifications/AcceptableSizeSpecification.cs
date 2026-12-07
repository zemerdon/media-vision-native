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
            var result = SeriesQualitySizePolicy.Check(
                subject.Series,
                subject.Episodes,
                quality,
                subject.Release.Size,
                _episodeService,
                _qualityDefinitions,
                _logger,
                information?.SeriesMedianRuntimes);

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
