using System;
using Equ;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Movies.Notifications
{
    public class MovieNotificationDefinition :
        ProviderDefinition,
        IEquatable<MovieNotificationDefinition>
    {
        private static readonly MemberwiseEqualityComparer<MovieNotificationDefinition> Comparer =
            MemberwiseEqualityComparer<MovieNotificationDefinition>.ByProperties;

        public bool OnGrab { get; set; }
        public bool OnDownload { get; set; }
        public bool OnUpgrade { get; set; }
        public bool OnRename { get; set; }
        public bool OnMovieAdded { get; set; }
        public bool OnMovieDelete { get; set; }
        public bool OnMovieFileDelete { get; set; }
        public bool OnMovieFileDeleteForUpgrade { get; set; }
        public bool OnHealthIssue { get; set; }
        public bool IncludeHealthWarnings { get; set; }
        public bool OnHealthRestored { get; set; }
        public bool OnApplicationUpdate { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsOnGrab { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsOnDownload { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsOnUpgrade { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsOnRename { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsOnMovieAdded { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsOnMovieDelete { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsOnMovieFileDelete { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsOnMovieFileDeleteForUpgrade { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsOnHealthIssue { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsOnHealthRestored { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsOnApplicationUpdate { get; set; }

        [MemberwiseEqualityIgnore]
        public override bool Enable =>
            OnGrab ||
            OnDownload ||
            OnRename ||
            OnMovieAdded ||
            OnMovieDelete ||
            OnMovieFileDelete ||
            OnHealthIssue ||
            OnHealthRestored ||
            OnApplicationUpdate;

        public bool Equals(MovieNotificationDefinition other)
        {
            return Comparer.Equals(this, other);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as MovieNotificationDefinition);
        }

        public override int GetHashCode()
        {
            return Comparer.GetHashCode(this);
        }
    }
}
