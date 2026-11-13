using System.Collections.Generic;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MediaFiles.MediaInfo;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.Movies;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Organizer
{
    public interface IMovieNamingSampleService
    {
        string GetMovieExample(MovieNamingConfig namingConfig);
        string GetMovieFolderExample(MovieNamingConfig namingConfig);
    }

    public class MovieNamingSampleService : IMovieNamingSampleService
    {
        private readonly IMovieFileNameBuilder _movieFileNameBuilder;

        public MovieNamingSampleService(IMovieFileNameBuilder movieFileNameBuilder)
        {
            _movieFileNameBuilder = movieFileNameBuilder;
        }

        public string GetMovieExample(MovieNamingConfig namingConfig)
        {
            try
            {
                return _movieFileNameBuilder.BuildFileName(
                    CreateSampleMovie(),
                    CreateSampleMovieFile(),
                    namingConfig);
            }
            catch (NamingFormatException)
            {
                return null;
            }
        }

        public string GetMovieFolderExample(MovieNamingConfig namingConfig)
        {
            try
            {
                return _movieFileNameBuilder.GetMovieFolder(
                    CreateSampleMovie(),
                    namingConfig);
            }
            catch (NamingFormatException)
            {
                return null;
            }
        }

        private static Movie CreateSampleMovie()
        {
            return new Movie
            {
                Id = 1,
                ImdbId = "tt0111161",
                TmdbId = 278,
                MetadataSource = MovieMetadataSource.Imdb,
                Title = "The Shawshank Redemption",
                OriginalTitle = "Les Évadés",
                Certification = "R",
                CollectionTitle = "The Movie's Collection",
                CollectionTmdbId = 123654,
                AlternateTitles = new List<MovieAlternateTitle>
                {
                    new MovieAlternateTitle
                    {
                        Ordering = 1,
                        Title = "Titel des Films",
                        Region = "DE",
                        Language = "de",
                        Types = "translation"
                    }
                },
                Year = 1994
            };
        }

        private static MovieFile CreateSampleMovieFile()
        {
            return new MovieFile
            {
                MovieId = 1,
                RelativePath = "The.Shawshank.Redemption.1994.Open.Matte.PROPER.REAL.1080p.BluRay.mkv",
                Path = "/movies/The Shawshank Redemption (1994)/The.Shawshank.Redemption.1994.Open.Matte.PROPER.REAL.1080p.BluRay.mkv",
                OriginalFilePath = "/downloads/The.Shawshank.Redemption.1994.Open.Matte.PROPER.REAL.1080p.BluRay.x265-MVTEST.mkv",
                SourceTitle = "The.Shawshank.Redemption.1994.Open.Matte.PROPER.REAL.1080p.BluRay.x265-MVTEST",
                ReleaseGroup = "FraMeSToR",
                Quality = new QualityModel(
                    Quality.Bluray1080p,
                    new Revision(version: 2, real: 1)),
                Edition = "Open Matte",
                MediaInfo = new MediaInfoModel
                {
                    VideoFormat = "hevc",
                    VideoCodecID = "x265",
                    VideoBitDepth = 10,
                    VideoMultiViewCount = 2,
                    VideoHdrFormat = HdrFormat.Hdr10,
                    AudioStreams =
                    [
                        new MediaInfoAudioStreamModel
                        {
                            Format = "eac3",
                            Channels = 6,
                            ChannelPositions = "5.1",
                            Language = "en"
                        },
                        new MediaInfoAudioStreamModel { Language = "de" }
                    ],
                    SubtitleStreams =
                    [
                        new MediaInfoSubtitleStreamModel { Language = "en" },
                        new MediaInfoSubtitleStreamModel { Language = "de" }
                    ]
                },
                CustomFormatIds = new List<int>()
            };
        }
    }
}
