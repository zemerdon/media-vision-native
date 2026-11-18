using System;
using System.Collections.Generic;
using System.IO;
using FluentValidation.Results;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.Movies.Metadata.Files;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Movies.Metadata
{
    public abstract class MovieMetadataBase<TSettings> : IMovieMetadata
        where TSettings : IProviderConfig, new()
    {
        public abstract string Name { get; }

        public Type ConfigContract => typeof(TSettings);

        public virtual ProviderMessage Message => null;

        public IEnumerable<ProviderDefinition> DefaultDefinitions =>
            new List<ProviderDefinition>();

        public ProviderDefinition Definition { get; set; }

        public ValidationResult Test()
        {
            return new ValidationResult();
        }

        public virtual string GetFilenameAfterMove(
            Movie movie,
            MovieFile movieFile,
            MovieMetadataFile metadataFile)
        {
            var existingFilename =
                Path.Combine(movie.Path, metadataFile.RelativePath);
            var extension =
                Path.GetExtension(existingFilename).TrimStart('.');

            return Path.ChangeExtension(
                Path.Combine(movie.Path, movieFile.RelativePath),
                extension);
        }

        public abstract Extras.Metadata.Files.MetadataFileResult MovieMetadata(
            Movie movie,
            MovieFile movieFile);

        public virtual object RequestAction(
            string action,
            IDictionary<string, string> query)
        {
            return null;
        }

        protected TSettings Settings => (TSettings)Definition.Settings;

        public override string ToString()
        {
            return GetType().Name;
        }
    }
}
