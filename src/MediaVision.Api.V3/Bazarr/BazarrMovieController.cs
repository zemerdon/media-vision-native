using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.MediaCover;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies;
using MediaVision.Core.Qualities;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Bazarr
{
    /// <summary>
    /// Radarr-format read projection for Bazarr. Native MovieResource must
    /// remain unaffected: Movie data/identity and file ownership stay in the
    /// Movies manager, never in the Series API or a shared lookup fallback.
    /// </summary>
    [V3ApiController("bazarr/movie")]
    public sealed class BazarrMovieController : Controller
    {
        private readonly IMovieService _movies;
        private readonly IMovieFileService _files;

        public BazarrMovieController(IMovieService movies, IMovieFileService files)
        {
            _movies = movies;
            _files = files;
        }

        [HttpGet]
        [Produces("application/json")]
        public List<BazarrMovieResource> AllMovies()
        {
            var filesByMovie = _files.GetAllFiles()
                .GroupBy(file => file.MovieId)
                .ToDictionary(group => group.Key, group => group.ToList());

            return _movies.GetAllMovies()
                .Select(movie => BazarrMovieResource.FromMovie(
                    movie, filesByMovie.GetValueOrDefault(movie.Id)))
                .ToList();
        }

        [HttpGet("{id:int}")]
        [Produces("application/json")]
        public ActionResult<BazarrMovieResource> GetMovie(int id)
        {
            var movie = _movies.GetAllMovies().FirstOrDefault(item => item.Id == id);
            if (movie == null)
            {
                return NotFound();
            }

            return BazarrMovieResource.FromMovie(movie, _files.GetFilesByMovie(id));
        }
    }

    public sealed class BazarrMovieResource
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string SortTitle { get; set; }
        public string Path { get; set; }
        public string Overview { get; set; }
        public string ImdbId { get; set; }
        public int TmdbId { get; set; }
        public int Year { get; set; }
        public bool Monitored { get; set; }
        public object OriginalLanguage { get; set; }
        public List<MediaCover> Images { get; set; }
        public List<MovieAlternateTitle> AlternateTitles { get; set; }
        public HashSet<int> Tags { get; set; }
        public bool HasFile { get; set; }
        public BazarrMovieFileResource MovieFile { get; set; }

        public static BazarrMovieResource FromMovie(Movie movie, IEnumerable<MovieFile> ownedFiles)
        {
            if (movie == null)
            {
                throw new ArgumentNullException(nameof(movie));
            }

            // Bazarr indexes one Radarr movieFile per Movie. Never silently
            // invent or choose an edition if multiple independent Movie files
            // exist. The film remains listed, but isn't offered for subtitle
            // indexing until the file association is unambiguous.
            var files = (ownedFiles ?? Enumerable.Empty<MovieFile>()).ToList();
            var selected = files.Count == 1 &&
                           !string.IsNullOrWhiteSpace(files[0].Path) &&
                           files[0].MovieId == movie.Id
                ? files[0]
                : null;

            return new BazarrMovieResource
            {
                Id = movie.Id,
                Title = movie.Title,
                SortTitle = movie.SortTitle ?? movie.Title,
                Path = movie.Path,
                Overview = movie.Overview ?? string.Empty,
                ImdbId = movie.ImdbId,
                TmdbId = movie.TmdbId,
                Year = movie.Year,
                Monitored = movie.Monitored,
                OriginalLanguage = string.IsNullOrWhiteSpace(movie.OriginalLanguage)
                    ? null : new { Name = movie.OriginalLanguage },
                Images = (movie.Images ?? new List<MediaCover>())
                    .Where(image => image != null).ToList(),
                AlternateTitles = (movie.AlternateTitles ?? new List<MovieAlternateTitle>())
                    .Where(title => title != null).ToList(),
                Tags = movie.Tags ?? new HashSet<int>(),
                HasFile = selected != null,
                MovieFile = selected == null ? null : new BazarrMovieFileResource
                {
                    Id = selected.Id,
                    MovieId = selected.MovieId,
                    Path = selected.Path,
                    Size = selected.Size,
                    Quality = selected.Quality ?? new QualityModel(Quality.Unknown),
                    Languages = selected.Languages ?? new List<MediaVision.Core.Languages.Language>(),
                    SceneName = selected.SourceTitle
                }
            };
        }
    }

    public sealed class BazarrMovieFileResource
    {
        public int Id { get; set; }
        public int MovieId { get; set; }
        public string Path { get; set; }
        public long Size { get; set; }
        public QualityModel Quality { get; set; }
        public List<MediaVision.Core.Languages.Language> Languages { get; set; }
        public string SceneName { get; set; }
    }
}
