using System;
using System.Collections.Generic;
using MediaVision.Core.MediaCover;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.Movies;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies
{
    public class MovieResource : RestResource
    {
        public string ImdbId { get; set; }
        public int TmdbId { get; set; }
        public MovieMetadataSource MetadataSource { get; set; }

        // True candidate lookup provenance; independent of persisted ownership.
        public MovieMetadataSource? LookupSource { get; set; }
        public int? LookupVerifiedTmdbYear { get; set; }
        public int? LookupVerifiedTmdbId { get; set; }
        public DateTime? LookupPremiere { get; set; }
        public string Title { get; set; }
        public string OriginalTitle { get; set; }
        public string CleanTitle { get; set; }
        public string SortTitle { get; set; }
        public int Year { get; set; }
        public int Runtime { get; set; }
        public string Overview { get; set; }
        public string Studio { get; set; }
        public string OriginalLanguage { get; set; }
        public List<string> Keywords { get; set; }
        public string Certification { get; set; }
        public double? ImdbRating { get; set; }

        // Display-only search metadata; never mapped back to the stored Movie.
        public List<string> PreviewActors { get; set; }
        public long? ImdbVotes { get; set; }
        public int CollectionId { get; set; }
        public MovieCollectionResource Collection { get; set; }
        public MovieStatusType Status { get; set; }
        public MovieStatusType MinimumAvailability { get; set; }
        public DateTime? InCinemas { get; set; }
        public DateTime? PhysicalRelease { get; set; }
        public DateTime? DigitalRelease { get; set; }
        public List<string> Genres { get; set; }
        public List<MediaCover> Images { get; set; }
        public List<MovieAlternateTitle> AlternateTitles { get; set; }
        public bool Monitored { get; set; }
        public string Path { get; set; }
        public int RootFolderId { get; set; }
        public int QualityProfileId { get; set; }
        public HashSet<int> Tags { get; set; }
        public string RootFolderPath { get; set; }
        public DateTime Added { get; set; }
        public DateTime? LastInfoSync { get; set; }
        public int MovieFileCount { get; set; }
        public long SizeOnDisk { get; set; }
    }

    public static class MovieResourceMapper
    {
        public static MovieResource ToResource(this MediaVision.Core.Movies.Movie model)
        {
            if (model == null)
            {
                return null;
            }

            return new MovieResource
            {
                Id = model.Id,
                ImdbId = model.ImdbId,
                TmdbId = model.TmdbId,
                MetadataSource = model.MetadataSource,
                LookupSource = (model as MovieSearchCandidate)?.LookupSource,
                LookupVerifiedTmdbYear = (model as MovieSearchCandidate)?.LookupVerifiedTmdbYear,
                LookupVerifiedTmdbId = (model as MovieSearchCandidate)?.LookupVerifiedTmdbId,
                LookupPremiere = (model as MovieSearchCandidate)?.LookupPremiere,
                Title = model.Title,
                OriginalTitle = model.OriginalTitle,
                CleanTitle = model.CleanTitle,
                SortTitle = model.SortTitle,
                Year = model.Year,
                Runtime = model.Runtime,
                Overview = model.Overview,
                Studio = model.Studio,
                OriginalLanguage = model.OriginalLanguage,
                Keywords = model.Keywords ?? new List<string>(),
                Certification = model.Certification,
                ImdbRating = model.ImdbRating,
                PreviewActors = (model as MovieSearchCandidate)?.PreviewActors,
                ImdbVotes = model.ImdbVotes,
                CollectionId = model.CollectionId,
                Status = model.Status,
                MinimumAvailability = model.MinimumAvailability,
                InCinemas = model.InCinemas,
                PhysicalRelease = model.PhysicalRelease,
                DigitalRelease = model.DigitalRelease,
                Collection = model.CollectionTmdbId > 0 || !string.IsNullOrWhiteSpace(model.CollectionTitle)
                    ? new MovieCollectionResource
                    {
                        Title = model.CollectionTitle,
                        TmdbId = model.CollectionTmdbId
                    }
                    : null,
                Genres = model.Genres,
                Images = model.Images,
                AlternateTitles = model.AlternateTitles,
                Monitored = model.Monitored,
                Path = model.Path,
                RootFolderId = model.RootFolderId,
                QualityProfileId = model.QualityProfileId,
                Tags = model.Tags ?? new HashSet<int>(),
                RootFolderPath = model.RootFolderPath,
                Added = model.Added,
                LastInfoSync = model.LastInfoSync
            };
        }

        public static MediaVision.Core.Movies.Movie ToModel(this MovieResource resource)
        {
            if (resource == null)
            {
                return null;
            }

            return new MediaVision.Core.Movies.Movie
            {
                Id = resource.Id,
                ImdbId = resource.ImdbId,
                TmdbId = resource.TmdbId,
                MetadataSource = resource.MetadataSource,
                Title = resource.Title,
                OriginalTitle = resource.OriginalTitle,
                CleanTitle = resource.CleanTitle,
                SortTitle = resource.SortTitle,
                Year = resource.Year,
                Runtime = resource.Runtime,
                Overview = resource.Overview,
                Studio = resource.Studio,
                OriginalLanguage = resource.OriginalLanguage,
                Keywords = resource.Keywords ?? new List<string>(),
                Certification = resource.Certification,
                ImdbRating = resource.ImdbRating,
                ImdbVotes = resource.ImdbVotes,
                CollectionId = resource.CollectionId,
                Status = resource.Status,
                MinimumAvailability = resource.MinimumAvailability,
                InCinemas = resource.InCinemas,
                PhysicalRelease = resource.PhysicalRelease,
                DigitalRelease = resource.DigitalRelease,
                CollectionTitle = resource.Collection?.Title,
                CollectionTmdbId = resource.Collection?.TmdbId ?? 0,
                Genres = resource.Genres ?? new List<string>(),
                Images = resource.Images ?? new List<MediaCover>(),
                AlternateTitles = resource.AlternateTitles ?? new List<MovieAlternateTitle>(),
                Monitored = resource.Monitored,
                Path = resource.Path,
                RootFolderId = resource.RootFolderId,
                QualityProfileId = resource.QualityProfileId,
                Tags = resource.Tags ?? new HashSet<int>(),
                RootFolderPath = resource.RootFolderPath,
                Added = resource.Added,
                LastInfoSync = resource.LastInfoSync
            };
        }
    }
}
