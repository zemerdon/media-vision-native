using MediaVision.Core.Extras.Metadata.Files;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies.Metadata.Files;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Movies.Metadata
{
    public interface IMovieMetadata : IProvider
    {
        string GetFilenameAfterMove(
            Movie movie,
            MovieFile movieFile,
            MovieMetadataFile metadataFile);

        MetadataFileResult MovieMetadata(Movie movie, MovieFile movieFile);
    }
}
