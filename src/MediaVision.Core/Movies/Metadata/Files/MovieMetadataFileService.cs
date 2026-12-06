using System;
using System.Collections.Generic;
using System.Linq;

namespace MediaVision.Core.Movies.Metadata.Files
{
    public interface IMovieMetadataFileService
    {
        List<MovieMetadataFile> GetFilesByMovie(int movieId);
        List<MovieMetadataFile> GetFilesByMovieFile(int movieFileId);
        MovieMetadataFile FindByMovieFileAndConsumer(
            int movieFileId,
            string consumer,
            MovieMetadataType type);
        void Upsert(MovieMetadataFile metadataFile);
        void Upsert(List<MovieMetadataFile> metadataFiles);
        void Delete(int id);
        void DeleteForMovieFile(int movieFileId);
    }

    public class MovieMetadataFileService : IMovieMetadataFileService
    {
        private readonly IMovieMetadataFileRepository _repository;

        public MovieMetadataFileService(IMovieMetadataFileRepository repository)
        {
            _repository = repository;
        }

        public List<MovieMetadataFile> GetFilesByMovie(int movieId)
        {
            return _repository.GetFilesByMovie(movieId);
        }

        public List<MovieMetadataFile> GetFilesByMovieFile(int movieFileId)
        {
            return _repository.GetFilesByMovieFile(movieFileId);
        }

        public MovieMetadataFile FindByMovieFileAndConsumer(
            int movieFileId,
            string consumer,
            MovieMetadataType type)
        {
            return _repository.FindByMovieFileAndConsumer(
                movieFileId,
                consumer,
                type);
        }

        public void Upsert(MovieMetadataFile metadataFile)
        {
            Upsert(new List<MovieMetadataFile> { metadataFile });
        }

        public void Upsert(List<MovieMetadataFile> metadataFiles)
        {
            metadataFiles.ForEach(file =>
            {
                file.LastUpdated = DateTime.UtcNow;

                if (file.Id == 0)
                {
                    file.Added = file.LastUpdated;
                }
            });

            _repository.InsertMany(
                metadataFiles.Where(file => file.Id == 0).ToList());
            _repository.UpdateMany(
                metadataFiles.Where(file => file.Id > 0).ToList());
        }

        public void Delete(int id)
        {
            _repository.Delete(id);
        }

        public void DeleteForMovieFile(int movieFileId)
        {
            _repository.DeleteForMovieFile(movieFileId);
        }
    }
}
