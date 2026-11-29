using MediaVision.Core.Download;
using MediaVision.Core.Optimization;
using MediaVision.Core.Parser.Model;
using NLog;

namespace MediaVision.Core.MediaFiles.EpisodeImport.Specifications
{
    public class HasAudioTrackSpecification : IImportDecisionEngineSpecification
    {
        private readonly Logger _logger;

        public HasAudioTrackSpecification(Logger logger)
        {
            _logger = logger;
        }

        public ImportSpecDecision IsSatisfiedBy(LocalEpisode localEpisode, DownloadClientItem downloadClientItem)
        {
            // Normal imports retain their existing behaviour, but Optimize
            // may delete a registered original. It must not proceed when
            // the actual completed video cannot be independently verified.
            if (localEpisode.OptimizationMinimumSavingsPercent.HasValue)
            {
                var info = localEpisode.MediaInfo;
                if (info == null ||
                    info.RunTime <= System.TimeSpan.Zero ||
                    info.AudioStreams?.Count is not > 0 ||
                    localEpisode.Episodes?.Count != 1)
                {
                    return ImportSpecDecision.Reject(
                        ImportRejectionReason.OptimizeUnverifiedMedia,
                        "Optimize requires readable completed Series video duration and audio metadata");
                }

                var qualityResolution = localEpisode.Quality?.Quality?.Resolution ?? 0;
                if (!OptimizationVideoResolution.Matches(
                    qualityResolution, info.Width, info.Height))
                {
                    return ImportSpecDecision.Reject(
                        ImportRejectionReason.OptimizeUnverifiedMedia,
                        $"Completed Series video {info.Width}x{info.Height} does not match the expected {qualityResolution}p quality");
                }

                // TV catalogue runtimes may include ad breaks (e.g. 42
                // minutes delivered for a 60-minute listing). Allow those
                // cuts, but reject unmistakable trailers/truncated episodes.
                var episode = localEpisode.Episodes[0];
                var expectedMinutes = episode.Runtime > 0
                    ? episode.Runtime : localEpisode.Series?.Runtime ?? 0;
                if (expectedMinutes <= 0 ||
                    info.RunTime.TotalMinutes < expectedMinutes * 0.60 ||
                    info.RunTime.TotalMinutes > expectedMinutes * 1.65)
                {
                    return ImportSpecDecision.Reject(
                        ImportRejectionReason.OptimizeUnverifiedMedia,
                        $"Completed Series runtime {info.RunTime} does not match expected episode length {expectedMinutes} minutes");
                }
            }

            if (localEpisode.MediaInfo == null)
            {
                _logger.Debug("Failed to get media info from the file, make sure ffprobe is available, skipping check");
                return ImportSpecDecision.Accept();
            }

            if (localEpisode.MediaInfo.AudioStreams == null || localEpisode.MediaInfo.AudioStreams.Count == 0)
            {
                _logger.Debug("No audio tracks found in file");

                return ImportSpecDecision.Reject(ImportRejectionReason.NoAudio, "No audio tracks detected");
            }

            return ImportSpecDecision.Accept();
        }
    }
}
