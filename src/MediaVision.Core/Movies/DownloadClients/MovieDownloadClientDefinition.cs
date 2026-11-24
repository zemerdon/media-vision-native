using System;
using Equ;
using MediaVision.Core.Download;

namespace MediaVision.Core.Movies.DownloadClients
{
    public class MovieDownloadClientDefinition : DownloadClientDefinitionBase, IEquatable<MovieDownloadClientDefinition>
    {
        private static readonly MemberwiseEqualityComparer<MovieDownloadClientDefinition> Comparer = MemberwiseEqualityComparer<MovieDownloadClientDefinition>.ByProperties;

        public bool Equals(MovieDownloadClientDefinition other)
        {
            return Comparer.Equals(this, other);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as MovieDownloadClientDefinition);
        }

        public override int GetHashCode()
        {
            return Comparer.GetHashCode(this);
        }
    }
}
