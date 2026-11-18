using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Annotations;
using MediaVision.Core.Indexers.FileList;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Movies.Indexers
{
    // Movie-owned categories and provider settings are persisted independently.
    public sealed class MovieFileListSettings : FileListSettings, IMovieRequiredIndexerFlagsSettings, IEquatable<MovieFileListSettings>
    {
        [FieldDefinition(11, Type = FieldType.Select, SelectOptions = typeof(IndexerFlags), Label = "IndexerSettingsRequiredFlags", HelpText = "IndexerSettingsRequiredFlagsHelpText", Advanced = true)]
        public IEnumerable<int> RequiredFlags { get; set; } = Array.Empty<int>();

        // The shared transport compares base-class properties only.
        // A Movie-only policy change must trigger provider persistence.
        // Prefer the Movie-specific overload to the inherited base-type
        // equality, which cannot see manager-owned required flags.
        public bool Equals(MovieFileListSettings other)
        {
            return Equals((object)other);
        }

        public override bool Equals(object obj)
        {
            return obj is MovieFileListSettings other &&
                   base.Equals(other) &&
                   (RequiredFlags ?? Array.Empty<int>())
                       .SequenceEqual(other.RequiredFlags ?? Array.Empty<int>());
        }

        public override int GetHashCode()
        {
            var hash = default(HashCode);
            hash.Add(base.GetHashCode());
            foreach (var flag in RequiredFlags ?? Array.Empty<int>())
            {
                hash.Add(flag);
            }

            return hash.ToHashCode();
        }

        public MovieFileListSettings()
        {
            Categories = new[]
            {
                (int)FileListCategories.MovieSd,
                (int)FileListCategories.MovieHd,
                (int)FileListCategories.MovieHdRo,
                (int)FileListCategories.Movie4K
            };
        }
    }
}
