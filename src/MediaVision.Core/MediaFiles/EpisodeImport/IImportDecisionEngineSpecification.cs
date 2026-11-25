using MediaVision.Core.Download;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.MediaFiles.EpisodeImport
{
    public interface IImportDecisionEngineSpecification
    {
        ImportSpecDecision IsSatisfiedBy(LocalEpisode localEpisode, DownloadClientItem downloadClientItem);
    }
}
