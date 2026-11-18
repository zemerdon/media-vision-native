using System;
using System.IO;
using System.Xml.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.Extras.Metadata.Files;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies.Metadata.Files;
using MediaVision.Core.Parser;
using NLog;

namespace MediaVision.Core.Movies.Metadata.Consumers.Xbmc
{
    public class MovieXbmcMetadata :
        MovieMetadataBase<MovieXbmcMetadataSettings>
    {
        private readonly Logger _logger;

        public MovieXbmcMetadata(Logger logger)
        {
            _logger = logger;
        }

        public override string Name => "Kodi (XBMC) / Emby";

        public override string GetFilenameAfterMove(
            Movie movie,
            MovieFile movieFile,
            MovieMetadataFile metadataFile)
        {
            return Path.Combine(
                movie.Path,
                GetMovieMetadataFilename(movieFile.RelativePath));
        }

        public override MetadataFileResult MovieMetadata(
            Movie movie,
            MovieFile movieFile)
        {
            if (!Settings.MovieMetadata)
            {
                return null;
            }

            _logger.Debug(
                "Generating Movie metadata for: {0}",
                Path.Combine(movie.Path, movieFile.RelativePath));

            var details = new XElement("movie");
            details.Add(new XElement("title", movie.Title));
            details.Add(
                new XElement(
                    "originaltitle",
                    movie.OriginalTitle.IsNotNullOrWhiteSpace()
                        ? movie.OriginalTitle
                        : movie.Title));
            details.Add(
                new XElement(
                    "sorttitle",
                    movie.SortTitle.IsNotNullOrWhiteSpace()
                        ? movie.SortTitle
                        : movie.Title.CleanMovieTitle()));

            if (movie.Overview.IsNotNullOrWhiteSpace())
            {
                details.Add(new XElement("plot", movie.Overview));
            }

            if (movie.Runtime > 0)
            {
                details.Add(new XElement("runtime", movie.Runtime));
            }

            if (movie.ImdbId.IsNotNullOrWhiteSpace())
            {
                details.Add(new XElement("id", movie.ImdbId));

                var imdbId = new XElement("uniqueid", movie.ImdbId);
                imdbId.SetAttributeValue("type", "imdb");
                imdbId.SetAttributeValue("default", true);
                details.Add(imdbId);
            }

            if (movie.TmdbId > 0)
            {
                var tmdbId = new XElement("uniqueid", movie.TmdbId);
                tmdbId.SetAttributeValue("type", "tmdb");
                details.Add(tmdbId);
            }

            foreach (var genre in movie.Genres)
            {
                details.Add(new XElement("genre", genre));
            }

            if (movie.Year > 0)
            {
                details.Add(new XElement("year", movie.Year));
            }

            var document = new XDocument(
                new XDeclaration("1.0", "utf-8", "yes"),
                details);

            var xmlResult = document.ToString();

            if (Settings.MovieMetadataUrl)
            {
                if (movie.ImdbId.IsNotNullOrWhiteSpace())
                {
                    xmlResult +=
                        Environment.NewLine +
                        $"https://www.imdb.com/title/{movie.ImdbId}";
                }

                if (movie.TmdbId > 0)
                {
                    xmlResult +=
                        Environment.NewLine +
                        $"https://www.themoviedb.org/movie/{movie.TmdbId}";
                }
            }

            return new MetadataFileResult(
                GetMovieMetadataFilename(movieFile.RelativePath),
                xmlResult);
        }

        private string GetMovieMetadataFilename(string movieFilePath)
        {
            if (Settings.UseMovieNfo)
            {
                return Path.Combine(
                    Path.GetDirectoryName(movieFilePath) ?? string.Empty,
                    "movie.nfo");
            }

            return Path.ChangeExtension(movieFilePath, "nfo");
        }
    }
}
