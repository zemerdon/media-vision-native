using System;
using Equ;
using MediaVision.Core.ImportLists;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Movies.ImportLists
{
    public class MovieImportListDefinition :
        ProviderDefinition,
        IEquatable<MovieImportListDefinition>
    {
        private static readonly MemberwiseEqualityComparer<MovieImportListDefinition> Comparer =
            MemberwiseEqualityComparer<MovieImportListDefinition>.ByProperties;

        public bool Enabled { get; set; }
        public bool EnableAutomaticAdd { get; set; }
        public bool SearchOnAdd { get; set; }
        public bool Monitored { get; set; }
        public MovieStatusType MinimumAvailability { get; set; }
        public int QualityProfileId { get; set; }
        public int RootFolderId { get; set; }

        [MemberwiseEqualityIgnore]
        public override bool Enable => Enabled;

        [MemberwiseEqualityIgnore]
        public MovieImportListStatus Status { get; set; }

        [MemberwiseEqualityIgnore]
        public ImportListType ListType { get; set; }

        [MemberwiseEqualityIgnore]
        public TimeSpan MinRefreshInterval { get; set; }

        public bool Equals(MovieImportListDefinition other)
        {
            return Comparer.Equals(this, other);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as MovieImportListDefinition);
        }

        public override int GetHashCode()
        {
            return Comparer.GetHashCode(this);
        }
    }
}
