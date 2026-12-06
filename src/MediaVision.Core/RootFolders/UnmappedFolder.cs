using System.Collections.Generic;

namespace MediaVision.Core.RootFolders
{
    public class UnmappedFolder
    {
        public string Name { get; set; }
        public string Path { get; set; }
        public string RelativePath { get; set; }

        // Non-destructive immediate-child season directory observations.
        // Numbers remain visible even for a conflicting prefixed title, but
        // SeasonFolderTitleConflict must always veto automatic identity
        // selection. These are not evidence of exhaustive released seasons.
        public List<int> SeasonNumbers { get; set; } = new List<int>();

        // Series only: unique matching-title premiere year from immediate
        // season-directory names. Unknown/ambiguous is null, never guessed.
        public int? SeasonFolderYear { get; set; }
        public int SeasonFolderYearLabelCount { get; set; }
        public int SeasonFolderEpisodeLabelCount { get; set; }
        public List<string> SeasonFolderEpisodeIdentityLabels { get; set; } = new List<string>();
        public bool SeasonFolderYearConflict { get; set; }
        public bool SeasonFolderTitleConflict { get; set; }
        public bool SeasonFolderEvidenceIncomplete { get; set; }

        // Series only: up to five UNVERIFIED alternate titles observed
        // in direct season directory names, for manual search assistance.
        // Never use these names for automatic identity or premiere-year inference.
        public List<string> SeasonFolderTitleHints { get; set; } = new List<string>();

        public List<string> SeasonFolderIdentityLabels { get; set; } = new List<string>();
        public int SeasonFolderIdentityDatedSeasonCount { get; set; }

        // Movies only: an optional read-only year extracted from a unique
        // immediate movie-file basename; unknown or conflicting means null.
        // This is an identity veto, never a missing-year inference.
        public int? MediaFileNameYear { get; set; }

        // Movies only: an optional title prefix derived from ONE immediate
        // movie filename with a single explicit year, never file contents.
        // It can veto a conflicting auto-match but cannot choose an identity.
        public string MediaFileNameTitle { get; set; }
    }
}
