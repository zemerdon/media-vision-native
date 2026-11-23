#pragma warning disable SA1117, SA1408, SA1513 // Local presentation of function arguments; semantic validation and tests remain enabled.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MediaVision.Core.MetadataSource.Imdb;

namespace MediaVision.Core.Tv
{
    public class SeriesEpisodeIdentityCandidate
    {
        public string ImdbId { get; set; }
        public string Title { get; set; }
        public int SeasonNumber { get; set; }
        public int EpisodeNumber { get; set; }
        public int RuntimeMinutes { get; set; }
    }

    public class SeriesEpisodeIdentityRow
    {
        public int EpisodeId { get; set; }
        public int TvdbEpisodeId { get; set; }
        public int SeasonNumber { get; set; }
        public int EpisodeNumber { get; set; }
        public string Title { get; set; }
        public int EpisodeFileId { get; set; }
        public bool Monitored { get; set; }
        public string ExistingForeignId { get; set; }
        public string SuggestedImdbId { get; set; }
        public string Status { get; set; }
        public string Reason { get; set; }
        public string Evidence { get; set; }
        public string FileName { get; set; }
        public List<SeriesEpisodeIdentityCandidate> Candidates { get; set; } = new();
    }

    public static class SeriesEpisodeIdentityMatching
    {
        // A Series owner's SxxEyy file numbering is authoritative for
        // correlating the *slot* to IMDb's numbering. Provider episode
        // titles and runtime are deliberately not evidence here: imported
        // libraries frequently lack titles, or the two sources disagree.
        private static readonly Regex EpisodeToken = new(
            @"(?<![A-Za-z0-9])S(?<season>\d{1,2})E(?<number>\d{1,3})(?:(?:E|[-+]E)(?<number>\d{1,3}))*(?!\d)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static bool FileContainsSlot(string filename, int season, int episode)
        {
            foreach (Match token in EpisodeToken.Matches(filename))
            {
                if (!int.TryParse(token.Groups["season"].Value, out var actualSeason) ||
                    actualSeason != season)
                {
                    continue;
                }

                foreach (Capture number in token.Groups["number"].Captures)
                {
                    if (int.TryParse(number.Value, out var actualEpisode) &&
                        actualEpisode == episode)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static string FormatImdbId(long value) =>
            value > 0 ? $"tt{value:D7}" : "";

        public static List<SeriesEpisodeIdentityRow> Match(
            IReadOnlyList<Episode> episodes,
            IReadOnlyList<ImdbEpisodeEntry> imdbEntries,
            IReadOnlyDictionary<int, string> decisions,
            IReadOnlyDictionary<int, string> filenames,
            bool excludeSeries)
        {
            var locals = episodes.Where(episode => episode.TvdbId > 0)
                .OrderBy(episode => episode.SeasonNumber)
                .ThenBy(episode => episode.EpisodeNumber)
                .ToList();
            var remote = imdbEntries.Where(entry => entry.Tconst > 0 &&
                entry.SeasonNumber >= 0 && entry.EpisodeNumber > 0).ToList();
            var duplicates = remote.GroupBy(entry => FormatImdbId(entry.Tconst))
                .Where(group => group.Count() > 1).Select(group => group.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Include all locally owned episode rows in the uniqueness
            // check, even rows that have already been converted to IMDb:
            // two records cannot both own the same Series SxxEyy slot.
            var localSlotCounts = episodes.GroupBy(item =>
                (item.SeasonNumber, item.EpisodeNumber))
                .ToDictionary(group => group.Key, group => group.Count());
            var remoteSlotGroups = remote.GroupBy(item =>
                (item.SeasonNumber, item.EpisodeNumber))
                .ToDictionary(group => group.Key, group => group.ToList());
            var rows = new List<SeriesEpisodeIdentityRow>();
            foreach (var episode in locals)
            {
                var fileName = filenames.TryGetValue(episode.EpisodeFileId, out var file)
                    ? file : "";
                var row = new SeriesEpisodeIdentityRow
                {
                    EpisodeId = episode.Id,
                    TvdbEpisodeId = episode.TvdbId,
                    SeasonNumber = episode.SeasonNumber,
                    EpisodeNumber = episode.EpisodeNumber,
                    Title = episode.Title,
                    EpisodeFileId = episode.EpisodeFileId,
                    Monitored = episode.Monitored,
                    ExistingForeignId = episode.ForeignId,
                    FileName = fileName,
                    Status = "unmatched",
                    Reason = "No unique verified IMDb episode identity was found."
                };
                rows.Add(row);
                if (excludeSeries ||
                    decisions.TryGetValue(episode.Id, out var decision) && decision == "ignored")
                {
                    row.Status = "excluded";
                    row.Reason = "Excluded by operator; no automatic change.";
                    continue;
                }

                if (decision == "applied" &&
                    episode.ForeignId?.StartsWith("tt", StringComparison.OrdinalIgnoreCase) == true)
                {
                    row.Status = "applied";
                    row.SuggestedImdbId = episode.ForeignId;
                    row.Reason = "Previously approved IMDb crosswalk retained.";
                    continue;
                }

                if (episode.ForeignId?.StartsWith("tt", StringComparison.OrdinalIgnoreCase) == true)
                {
                    row.Status = "review";
                    row.Reason = "Existing IMDb ID lacks a reconciliation audit record; verify manually.";
                    continue;
                }

                var slot = (episode.SeasonNumber, episode.EpisodeNumber);
                remoteSlotGroups.TryGetValue(slot, out var slotCandidates);
                row.Candidates = (slotCandidates ?? new List<ImdbEpisodeEntry>())
                    .Take(12)
                    .Select(entry => new SeriesEpisodeIdentityCandidate
                    {
                        ImdbId = FormatImdbId(entry.Tconst),
                        Title = entry.PrimaryTitle ?? entry.OriginalTitle,
                        SeasonNumber = entry.SeasonNumber,
                        EpisodeNumber = entry.EpisodeNumber,
                        RuntimeMinutes = entry.RuntimeMinutes
                    })
                    .ToList();

                if (episode.SeasonNumber < 0 || episode.EpisodeNumber < 1)
                {
                    row.Status = "review";
                    row.Reason = "Invalid local season/episode number; no guessing.";
                    continue;
                }

                if (localSlotCounts[slot] != 1)
                {
                    row.Status = "review";
                    row.Reason = "Duplicate local season/episode number; no unique slot.";
                    continue;
                }

                if (slotCandidates == null || slotCandidates.Count == 0)
                {
                    row.Status = "unmatched";
                    row.Reason = "IMDb has no episode in this season/episode slot.";
                    continue;
                }

                if (slotCandidates.Count != 1)
                {
                    row.Status = "review";
                    row.Reason = "IMDb has multiple episodes for this season/episode number.";
                    continue;
                }

                var match = slotCandidates[0];
                var targetId = FormatImdbId(match.Tconst);
                if (duplicates.Contains(targetId))
                {
                    row.Status = "review";
                    row.Reason = "IMDb episode ID occurs more than once in its inventory.";
                    continue;
                }

                // When there is an existing linked media file, its SxxEyy
                // convention is the user's explicit organizational evidence.
                // Accept 1- or 2-digit seasons (S0E01, S00E01, S01E01,
                // S1E1) and common multi-episode S01E01E02 naming.
                // A filename without its expected slot is NOT silently
                // overridden by either metadata provider's own numbering.
                if (episode.EpisodeFileId > 0 &&
                    (string.IsNullOrWhiteSpace(fileName) ||
                     !FileContainsSlot(fileName, episode.SeasonNumber, episode.EpisodeNumber)))
                {
                    row.Status = "review";
                    row.Reason = "Linked filename does not confirm this SxxEyy slot.";
                    continue;
                }

                row.Status = "verified";
                row.SuggestedImdbId = targetId;
                row.Reason = "Unique season/episode slot agrees across the existing library and IMDb.";
                row.Evidence =
                    "Series IMDb parent verified; unique local and IMDb SxxEyy numbering" +
                    (episode.EpisodeFileId > 0
                        ? "; linked filename confirms the user's SxxEyy naming"
                        : "; no linked file, metadata slot only") +
                    "; episode titles and runtimes ignored by numbering-first policy.";
            }

            // Any two locals claiming the same IMDb ID is ambiguous,
            // regardless of matching heuristics. Never auto-approve.
            foreach (var group in rows.Where(row => row.Status == "verified")
                         .GroupBy(row => row.SuggestedImdbId, StringComparer.OrdinalIgnoreCase)
                         .Where(group => group.Count() > 1))
            {
                foreach (var row in group)
                {
                    row.Status = "review";
                    row.Reason = "Multiple local episodes claim the same IMDb ID.";
                    row.SuggestedImdbId = null;
                    row.Evidence = "";
                }
            }

            return rows;
        }
    }
}
