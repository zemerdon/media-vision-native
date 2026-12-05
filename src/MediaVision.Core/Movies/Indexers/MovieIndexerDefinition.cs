using System;
using Equ;
using MediaVision.Core.Indexers;

namespace MediaVision.Core.Movies.Indexers
{
    public class MovieIndexerDefinition : IndexerDefinitionBase, IEquatable<MovieIndexerDefinition>
    {
        private static readonly MemberwiseEqualityComparer<MovieIndexerDefinition> Comparer = MemberwiseEqualityComparer<MovieIndexerDefinition>.ByProperties;

        [MemberwiseEqualityIgnore]
        public MovieIndexerStatus Status { get; set; }

        public bool Equals(MovieIndexerDefinition other)
        {
            return Comparer.Equals(this, other);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as MovieIndexerDefinition);
        }

        public override int GetHashCode()
        {
            return Comparer.GetHashCode(this);
        }
    }
}
