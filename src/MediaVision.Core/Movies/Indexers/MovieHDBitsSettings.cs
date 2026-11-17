using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Annotations;
using MediaVision.Core.Indexers.HDBits;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Movies.Indexers
{
    // The MovieIndexerDefinition persists this manager-owned settings contract.
    // The common HDBits transport is constructed from it without touching Series rows.
    public class MovieHDBitsSettings : HDBitsSettings, IMovieRequiredIndexerFlagsSettings, IEquatable<MovieHDBitsSettings>
    {
        [FieldDefinition(12, Type = FieldType.Select, SelectOptions = typeof(IndexerFlags), Label = "IndexerSettingsRequiredFlags", HelpText = "IndexerSettingsRequiredFlagsHelpText", Advanced = true)]
        public IEnumerable<int> RequiredFlags { get; set; } = Array.Empty<int>();

        // The shared transport compares base-class properties only.
        // A Movie-only policy change must trigger provider persistence.
        // Prefer the Movie-specific overload to the inherited base-type
        // equality, which cannot see manager-owned required flags.
        public bool Equals(MovieHDBitsSettings other)
        {
            return Equals((object)other);
        }

        public override bool Equals(object obj)
        {
            return obj is MovieHDBitsSettings other &&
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

        public MovieHDBitsSettings()
        {
            Categories = new[] { (int)HdBitsCategory.Movie, (int)HdBitsCategory.Documentary };
        }
    }
}
