using System;
using System.IO;
using MediaVision.Common.Extensions;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies.RootFolders;
using MediaVision.Core.Organizer;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Movies
{
    public interface IMoviePathBuilder
    {
        string BuildPath(Movie movie);
        string BuildFilePath(Movie movie, MovieFile movieFile);
        string BuildFilePath(Movie movie, string sourceFilePath, QualityModel quality);
        string BuildFilePath(Movie movie, string sourceFilePath, QualityModel quality, string edition);
    }

    public class MoviePathBuilder : IMoviePathBuilder
    {
        private readonly IMovieRootFolderService _rootFolderService;
        private readonly IMovieFileNameBuilder _fileNameBuilder;

        public MoviePathBuilder(
            IMovieRootFolderService rootFolderService,
            IMovieFileNameBuilder fileNameBuilder)
        {
            _rootFolderService = rootFolderService;
            _fileNameBuilder = fileNameBuilder;
        }

        public string BuildPath(Movie movie)
        {
            if (movie.RootFolderId <= 0)
            {
                throw new ArgumentException("Movie root folder was not assigned", nameof(movie));
            }

            var rootFolder = _rootFolderService.Get(movie.RootFolderId);
            var folderName = _fileNameBuilder.GetMovieFolder(movie);

            return Path.Combine(rootFolder.Path, folderName);
        }

        public string BuildFilePath(Movie movie, MovieFile movieFile)
        {
            var moviePath = movie.Path.IsNotNullOrWhiteSpace() ? movie.Path : BuildPath(movie);
            var sourceFilePath = movieFile.Path.IsNotNullOrWhiteSpace()
                ? movieFile.Path
                : movieFile.RelativePath;
            var fileName = _fileNameBuilder.BuildFileName(movie, movieFile);
            var extension = Path.GetExtension(sourceFilePath);

            return Path.Combine(moviePath, fileName + extension);
        }

        public string BuildFilePath(Movie movie, string sourceFilePath, QualityModel quality)
        {
            var moviePath = movie.Path.IsNotNullOrWhiteSpace() ? movie.Path : BuildPath(movie);
            var fileName = _fileNameBuilder.BuildFileName(movie, sourceFilePath, quality);
            var extension = Path.GetExtension(sourceFilePath);

            return Path.Combine(moviePath, fileName + extension);
        }

        public string BuildFilePath(
            Movie movie,
            string sourceFilePath,
            QualityModel quality,
            string edition)
        {
            var moviePath = movie.Path.IsNotNullOrWhiteSpace() ? movie.Path : BuildPath(movie);
            var fileName = _fileNameBuilder.BuildFileName(
                movie,
                sourceFilePath,
                quality,
                null,
                edition);
            var extension = Path.GetExtension(sourceFilePath);

            return Path.Combine(moviePath, fileName + extension);
        }
    }
}
