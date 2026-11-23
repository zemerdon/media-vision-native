#pragma warning disable SA1117, SA1408, SA1513 // Local presentation of function arguments; semantic validation and tests remain enabled.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MediaVision.Core.MediaFiles;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;
using NLog;

namespace MediaVision.Core.Tv
{
    public class SeriesEpisodeIdentitySummary
    {
        public int SeriesId { get; set; }
        public string Title { get; set; }
        public int TvdbId { get; set; }
        public string ImdbId { get; set; }
        public int Year { get; set; }
        public string MetadataSource { get; set; }
        public bool NeedsImdbIdentity => string.IsNullOrWhiteSpace(ImdbId) ||
            MetadataSource != "imdb";
        public int LegacyEpisodes { get; set; }
        public int EpisodesWithFiles { get; set; }
        public int AppliedMappings { get; set; }
        public bool Excluded { get; set; }
        public string Status { get; set; }
    }

    public class SeriesEpisodeIdentityPreview
    {
        public int SeriesId { get; set; }
        public string SeriesTitle { get; set; }
        public int TvdbId { get; set; }
        public string ImdbId { get; set; }
        public bool SeriesExcluded { get; set; }
        public string VerificationToken { get; set; }
        public string YearEvidence { get; set; }
        public List<string> Blockers { get; set; } = new();
        public List<SeriesEpisodeIdentityRow> Episodes { get; set; } = new();
        public int Verified => Episodes.Count(row => row.Status == "verified");
        public int Review => Episodes.Count(row => row.Status == "review");
        public int Unmatched => Episodes.Count(row => row.Status == "unmatched");
        public int Excluded => Episodes.Count(row => row.Status == "excluded");
        public int Applied => Episodes.Count(row => row.Status == "applied");
        public bool CanApply => Blockers.Count == 0 && Verified > 0;
    }

    public class SeriesEpisodeIdentityApplyResult
    {
        public int SeriesId { get; set; }
        public int Applied { get; set; }
        public int Preserved { get; set; }
        public string Message { get; set; }
    }

    public class SeriesEpisodeIdentityFixMatchResult
    {
        public int SeriesId { get; set; }
        public string OriginalImdbId { get; set; }
        public string VerifiedImdbId { get; set; }
        public string Title { get; set; }
        public int ImdbStartYear { get; set; }
        public string Message { get; set; }
    }

    public interface ISeriesEpisodeIdentityReconciliationService
    {
        List<SeriesEpisodeIdentitySummary> List();
        SeriesEpisodeIdentityPreview Preview(int seriesId);
        SeriesEpisodeIdentityFixMatchResult FixMatch(
            int seriesId, string expectedImdbId, string verifiedImdbId);
        SeriesEpisodeIdentityApplyResult ApplyVerified(int seriesId, string token);
        SeriesEpisodeIdentityApplyResult ApplyManual(int seriesId, int episodeId, string imdbEpisodeId, string token);
        void ExcludeSeries(int seriesId, bool excluded);
        void ExcludeEpisode(int seriesId, int episodeId, bool excluded);
        void Undo(int seriesId, int episodeId);
        List<SeriesEpisodeIdentityHistoryEntry> History(int seriesId);
    }

    public class SeriesEpisodeIdentityReconciliationService : ISeriesEpisodeIdentityReconciliationService
    {
        private readonly ISeriesService _seriesService;
        private readonly IEpisodeService _episodes;
        private readonly IMediaFileRepository _files;
        private readonly ISeriesImdbMetadataLookup _imdb;
        private readonly ISeriesEpisodeIdentityStore _store;
        private readonly Logger _logger;

        public SeriesEpisodeIdentityReconciliationService(
            ISeriesService seriesService,
            IEpisodeService episodes,
            IMediaFileRepository files,
            ISeriesImdbMetadataLookup imdb,
            ISeriesEpisodeIdentityStore store,
            Logger logger)
        {
            _seriesService = seriesService;
            _episodes = episodes;
            _files = files;
            _imdb = imdb;
            _store = store;
            _logger = logger;
        }

        public List<SeriesEpisodeIdentitySummary> List()
        {
            // A single Series-only episode query; don't query IMDb for every
            // Series during initial browsing, avoiding hundreds of requests.
            var series = _seriesService.GetAllSeries();
            var knownIds = series.Select(item => item.Id).ToHashSet();

            // Bound the SQL IN expression: large imported libraries can
            // exceed SQLite's per-statement parameter limit.
            var imported = new List<Episode>();
            var ids = series.Select(item => item.Id).ToList();
            for (var offset = 0; offset < ids.Count; offset += 250)
            {
                imported.AddRange(_episodes.GetEpisodesBySeries(ids.Skip(offset).Take(250).ToList()));
            }

            var legacy = imported
                .Where(episode => episode.SeriesId > 0 && knownIds.Contains(episode.SeriesId) &&
                    episode.TvdbId > 0)
                .GroupBy(episode => episode.SeriesId)
                .ToDictionary(group => group.Key, group => group.ToList());
            var excluded = _store.GetExclusions();
            var links = _store.GetAppliedCounts();

            return series
                .Where(item => legacy.ContainsKey(item.Id))
                .OrderBy(item => item.Title)
                .Select(item =>
                {
                    var rows = legacy[item.Id];
                    var applied = links.GetValueOrDefault(item.Id);
                    var isExcluded = excluded.GetValueOrDefault(item.Id);
                    return new SeriesEpisodeIdentitySummary
                    {
                        SeriesId = item.Id,
                        Title = item.Title,
                        TvdbId = item.TvdbId,
                        ImdbId = item.ImdbId,
                        Year = item.Year,
                        MetadataSource = item.MetadataSource == SeriesMetadataSource.Imdb ? "imdb" : "tvdb",
                        LegacyEpisodes = rows.Count,
                        EpisodesWithFiles = rows.Count(row => row.EpisodeFileId > 0),
                        AppliedMappings = applied,
                        Excluded = isExcluded,
                        Status = isExcluded ? "excluded" :
                            string.IsNullOrWhiteSpace(item.ImdbId) ? "missing-imdb-series-id" :
                            item.MetadataSource != SeriesMetadataSource.Imdb ? "tvdb-managed" :
                            applied == rows.Count ? "completed" : "needs-reconciliation"
                    };
                }).ToList();
        }

        public SeriesEpisodeIdentityPreview Preview(int seriesId)
        {
            var series = GetSeries(seriesId);
            var preview = new SeriesEpisodeIdentityPreview
            {
                SeriesId = series.Id,
                SeriesTitle = series.Title,
                ImdbId = series.ImdbId,
                TvdbId = series.TvdbId,
                SeriesExcluded = _store.GetExclusions().GetValueOrDefault(series.Id)
            };

            var episodes = _episodes.GetEpisodeBySeries(seriesId);
            if (episodes.Count == 0)
            {
                preview.Blockers.Add("No local episodes are available to reconcile.");
                return preview;
            }

            if (string.IsNullOrWhiteSpace(series.ImdbId) ||
                !System.Text.RegularExpressions.Regex.IsMatch(
                    series.ImdbId, @"^tt[0-9]{7,12}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                preview.Blockers.Add(
                    "Verified Series IMDb ID is missing. Establish the correct Series identity first.");
                return preview;
            }

            if (series.MetadataSource != SeriesMetadataSource.Imdb)
            {
                preview.Blockers.Add(
                    "Series is not IMDb-managed. Convert the Series provider using the existing verified conversion preview before applying episode IDs.");
            }

            if (preview.SeriesExcluded)
            {
                preview.Blockers.Add("Series is excluded by operator.");
            }

            List<ImdbEpisodeEntry> remote;
            try
            {
                var seriesEntry = _imdb.GetSeries(series.ImdbId);
                if (seriesEntry == null ||
                    !string.Equals(
                        SeriesEpisodeIdentityMatching.FormatImdbId(seriesEntry.Tconst),
                        series.ImdbId, StringComparison.OrdinalIgnoreCase))
                {
                    preview.Blockers.Add(
                        "The Series IMDb parent identity could not be verified. Check the Series IMDb ID.");
                    return preview;
                }

                remote = _imdb.GetEpisodes(series.ImdbId);
                if (remote == null || remote.Count == 0)
                {
                    preview.Blockers.Add(
                        "IMDb dataset returned no episode inventory. Refresh the API dataset before retrying.");
                    return preview;
                }
                var expectedParent = seriesEntry.Tconst;
                if (remote.Any(entry => entry.ParentTconst != expectedParent))
                {
                    preview.Blockers.Add(
                        "IMDb episode inventory contains a conflicting parent Series ID.");
                    return preview;
                }

                // A pilot can precede the first regular broadcast season by
                // one calendar year. This is NOT a generic ±1 fuzzy year
                // bypass: require same immutable IMDb parent ID (above),
                // corresponding normalized Series name, a library FirstAired
                // date consistent with its own year, and an independently
                // indexed S01E01 in both local and IMDb inventories.
                // Everything outside this narrow evidence case still blocks.
                if (seriesEntry.StartYear > 0 && series.Year > 0 &&
                    seriesEntry.StartYear != series.Year)
                {
                    if (!PilotYearDifferenceIsCorroborated(
                            series, seriesEntry, episodes, remote))
                    {
                        preview.Blockers.Add(
                            $"IMDb lists Series {series.ImdbId} from {seriesEntry.StartYear}, " +
                            $"but the library uses {series.Year}. The identity/year difference " +
                            "lacks the first-season evidence required for a safe reconciliation.");
                        return preview;
                    }

                    preview.YearEvidence =
                        $"IMDb start year {seriesEntry.StartYear}; library first-airing " +
                        $"year {series.Year}. Same IMDb parent, matching Series title, " +
                        "and S01E01 inventory corroborate a one-year pilot/season " +
                        "offset. No metadata year or episode ID was changed.";
                }
            }
            catch (Exception exception)
            {
                _logger.Warn(exception,
                    "Unable to preview Series episode reconciliation for Series {0}", seriesId);
                preview.Blockers.Add(
                    "IMDb episode inventory is unavailable or invalid. Existing records were not changed.");
                return preview;
            }

            var links = _store.GetLinks(seriesId)
                .ToDictionary(link => link.EpisodeId);
            var decisions = links.ToDictionary(link => link.Key,
                link => link.Value.Decision);
            var filenames = _files.GetFilesBySeries(seriesId)
                .ToDictionary(file => file.Id, file => file.GetSceneOrFileName());
            preview.Episodes = SeriesEpisodeIdentityMatching.Match(
                episodes, remote, decisions, filenames, preview.SeriesExcluded);

            // An applied row is only trustworthy when its durable link still
            // agrees with the local record and was not silently remapped.
            foreach (var row in preview.Episodes.Where(row => row.Status == "applied"))
            {
                if (!links.TryGetValue(row.EpisodeId, out var link) ||
                    link.Decision != "applied" ||
                    link.ImdbEpisodeId != row.ExistingForeignId ||
                    link.EpisodeFileId != row.EpisodeFileId ||
                    link.SeasonNumber != row.SeasonNumber ||
                    link.EpisodeNumber != row.EpisodeNumber)
                {
                    row.Status = "review";
                    row.Reason = "Saved mapping no longer agrees with current episode state.";
                    row.SuggestedImdbId = null;
                }
            }

            preview.VerificationToken = MakeToken(
                series, preview.Episodes, remote, links.Values);
            return preview;
        }

        private static bool PilotYearDifferenceIsCorroborated(
            Series local,
            ImdbTitleEntry remoteTitle,
            IReadOnlyCollection<Episode> localEpisodes,
            IReadOnlyCollection<ImdbEpisodeEntry> remoteEpisodes)
        {
            if (remoteTitle.StartYear < 1900 ||
                local.Year != remoteTitle.StartYear + 1 ||
                local.FirstAired?.Year != local.Year ||
                !string.Equals(remoteTitle.TitleType, "tvSeries", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(remoteTitle.TitleType, "tvMiniSeries", StringComparison.OrdinalIgnoreCase) ||
                !localEpisodes.Any(episode =>
                    episode.SeasonNumber == 1 && episode.EpisodeNumber == 1) ||
                !remoteEpisodes.Any(episode =>
                    episode.SeasonNumber == 1 && episode.EpisodeNumber == 1))
            {
                return false;
            }

            var normalized = TitleSearchNormalizer.NormalizeQuery(local.Title);
            return !string.IsNullOrWhiteSpace(normalized) &&
                (string.Equals(normalized,
                    TitleSearchNormalizer.NormalizeQuery(remoteTitle.PrimaryTitle),
                    StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(normalized,
                    TitleSearchNormalizer.NormalizeQuery(remoteTitle.OriginalTitle),
                    StringComparison.OrdinalIgnoreCase));
        }

        public SeriesEpisodeIdentityFixMatchResult FixMatch(
            int seriesId, string expectedImdbId, string verifiedImdbId)
        {
            // Dedicated parent-identity correction for a user-chosen IMDb
            // candidate. Never refresh or reconcile any episode in this
            // transaction. Re-read the live record before mutating it.
            var series = GetSeries(seriesId);
            if (!string.Equals(series.ImdbId ?? string.Empty,
                    expectedImdbId ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Series IMDb identity changed after the candidate was selected. Reload and review.");
            }

            if (series.MetadataSource != SeriesMetadataSource.Imdb &&
                series.MetadataSource != SeriesMetadataSource.Tvdb)
            {
                throw new InvalidOperationException(
                    "Only existing IMDb- or TVDB-managed Series can be fixed with an IMDb Series identity.");
            }

            if (string.IsNullOrWhiteSpace(verifiedImdbId) ||
                !System.Text.RegularExpressions.Regex.IsMatch(
                    verifiedImdbId, @"^tt[0-9]{7,12}$",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                throw new InvalidOperationException("A valid selected IMDb Series ID is required.");
            }

            var remote = _imdb.GetSeries(verifiedImdbId);
            if (remote == null ||
                !string.Equals(SeriesEpisodeIdentityMatching.FormatImdbId(remote.Tconst),
                    verifiedImdbId, StringComparison.OrdinalIgnoreCase) ||
                remote.TitleType is not ("tvSeries" or "tvMiniSeries"))
            {
                throw new InvalidOperationException(
                    "The chosen IMDb ID does not resolve to an independently verified Series record.");
            }

            // This is an EXPLICIT operator-selected manual parent correction,
            // not an automated match. The operator is the authority on whether
            // different titles, regional release years or undocumented seasons
            // describe the same Series. Do not reuse automated title/year/
            // episode-inventory blockers here. The IMDb ID must still resolve
            // to the selected Series-type record, and ownership uniqueness and
            // the fresh expected-ID check remain database-integrity safeguards.
            //
            // Do not silently rewrite or delete already-applied episode
            // crosswalks; they remain available for separate operator review.
            var existingApplied = _store.GetLinks(seriesId)
                .Count(link => link.Decision == "applied");

            var owner = _seriesService.FindByImdbId(verifiedImdbId);
            if (owner != null && owner.Id != seriesId)
            {
                throw new InvalidOperationException(
                    "This IMDb identity already belongs to a different imported Series.");
            }

            var original = series.ImdbId;
            if (!string.Equals(original, verifiedImdbId, StringComparison.OrdinalIgnoreCase) ||
                series.MetadataSource != SeriesMetadataSource.Imdb)
            {
                // The selected parent IMDb Series is verified; never make an
                // operator convert metadata ownership before Fix Match.
                // This deliberately updates only the Series parent; no
                // episode renumbering, paths or download settings.
                series.ImdbId = verifiedImdbId.ToLowerInvariant();
                series.MetadataSource = SeriesMetadataSource.Imdb;
                _seriesService.UpdateSeries(
                    series, updateEpisodesToMatchSeason: false, publishUpdatedEvent: false);
                _logger.Info(
                    "Operator verified IMDb parent identity for Series {0}; original {1}, verified {2}; local episode IDs, TVDB IDs, files and monitoring retained.",
                    seriesId, original, series.ImdbId);
            }

            return new SeriesEpisodeIdentityFixMatchResult
            {
                SeriesId = seriesId,
                OriginalImdbId = original,
                VerifiedImdbId = series.ImdbId,
                Title = series.Title,
                ImdbStartYear = remote.StartYear,
                Message = "Operator-selected IMDb Series identity saved. Different titles, years and season inventories do not block manual selection. Episode IDs, media, files, TVDB IDs and the original library release year were preserved." +
                          (existingApplied > 0
                              ? $" Review {existingApplied} existing episode crosswalk(s) separately; none were changed."
                              : " Refresh the read-only episode reconciliation preview when ready.")
            };
        }

        public SeriesEpisodeIdentityApplyResult ApplyVerified(int seriesId, string token)
        {
            var preview = RequireCurrentPreview(seriesId, token);
            var verified = preview.Episodes.Where(row => row.Status == "verified").ToList();
            if (verified.Count == 0)
            {
                throw new InvalidOperationException("No unique numbering-matched episode IDs can be applied.");
            }

            var applied = _store.Apply(seriesId, verified);
            _logger.Info(
                "Applied {0} SxxEyy-matched Series IMDb episode IDs for Series {1}; titles ignored, TVDB IDs, episode ordering, file links and monitoring retained.",
                applied, seriesId);
            return new SeriesEpisodeIdentityApplyResult
            {
                SeriesId = seriesId,
                Applied = applied,
                Preserved = preview.Episodes.Count - applied,
                Message = "SxxEyy-matched IDs applied. Unmatched, excluded and conflicting slots were preserved; episode titles were not compared."
            };
        }

        public SeriesEpisodeIdentityApplyResult ApplyManual(
            int seriesId, int episodeId, string imdbEpisodeId, string token)
        {
            var preview = RequireCurrentPreview(seriesId, token);
            var row = preview.Episodes.SingleOrDefault(item => item.EpisodeId == episodeId);
            if (row == null || row.Status is "applied" or "excluded" ||
                row.Status != "review" && row.Status != "unmatched" ||
                string.IsNullOrWhiteSpace(imdbEpisodeId) ||
                !row.Candidates.Any(candidate => string.Equals(
                    candidate.ImdbId, imdbEpisodeId, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException(
                    "Manual choice is not a current independently fetched IMDb candidate for this episode.");
            }

            if (preview.Episodes.Any(other => other.EpisodeId != episodeId &&
                (other.Status == "applied" || other.Status == "verified") &&
                string.Equals(other.Status == "applied" ? other.ExistingForeignId : other.SuggestedImdbId,
                    imdbEpisodeId, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException(
                    "IMDb episode ID is already verified or applied to a different local episode.");
            }

            // The operator explicitly approves an otherwise ambiguous match
            // from the independently verified same-Series candidate inventory.
            row.Status = "manual";
            row.SuggestedImdbId = imdbEpisodeId;
            row.Evidence = "Operator explicitly selected current IMDb candidate after reviewing Series-specific episode evidence.";
            _store.Apply(seriesId, new List<SeriesEpisodeIdentityRow> { row });
            return new SeriesEpisodeIdentityApplyResult
            {
                SeriesId = seriesId,
                Applied = 1,
                Preserved = preview.Episodes.Count - 1,
                Message = "Operator-approved IMDb episode crosswalk saved; previous TVDB identity retained."
            };
        }

        public void ExcludeSeries(int seriesId, bool excluded)
        {
            GetSeries(seriesId);
            _store.SetSeriesExcluded(seriesId, excluded);
        }

        public void ExcludeEpisode(int seriesId, int episodeId, bool excluded)
        {
            GetSeries(seriesId);
            var episode = _episodes.GetEpisode(episodeId);
            if (episode == null || episode.SeriesId != seriesId || episode.TvdbId <= 0)
            {
                throw new InvalidOperationException("This is not a legacy TVDB episode in the selected Series.");
            }

            _store.SetEpisodeIgnored(episode, excluded);
        }

        public void Undo(int seriesId, int episodeId)
        {
            GetSeries(seriesId);
            var episode = _episodes.GetEpisode(episodeId);
            if (episode == null || episode.SeriesId != seriesId)
            {
                throw new InvalidOperationException("Episode is not part of the selected Series.");
            }

            _store.Undo(episode);
        }

        public List<SeriesEpisodeIdentityHistoryEntry> History(int seriesId)
        {
            GetSeries(seriesId);
            return _store.GetHistory(seriesId);
        }

        private Series GetSeries(int seriesId)
        {
            if (seriesId <= 0)
            {
                throw new InvalidOperationException("Series ID must be positive.");
            }

            var series = _seriesService.GetSeries(seriesId);
            return series ?? throw new InvalidOperationException(
                "Series is missing; no episode identity changes permitted.");
        }

        private SeriesEpisodeIdentityPreview RequireCurrentPreview(int seriesId, string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new InvalidOperationException(
                    "A current Scan & Preview verification token is mandatory.");
            }

            var preview = Preview(seriesId);
            if (preview.Blockers.Count != 0 || preview.VerificationToken != token)
            {
                throw new InvalidOperationException(
                    "Series, episode identity, provider inventory or exclusions changed since preview. Scan again; no mappings applied.");
            }

            return preview;
        }

        private static string MakeToken(
            Series series,
            IEnumerable<SeriesEpisodeIdentityRow> rows,
            IEnumerable<ImdbEpisodeEntry> imdb,
            IEnumerable<SeriesEpisodeIdentityLink> links)
        {
            var buffer = new StringBuilder()
                .Append(series.Id).Append('|').Append(series.ImdbId).Append('|')
                .Append(series.TvdbId).Append('|').Append((int)series.MetadataSource)
                .Append('|').Append(series.Year);
            foreach (var row in rows.OrderBy(item => item.EpisodeId))
            {
                buffer.Append('|').Append(row.EpisodeId).Append(':')
                    .Append(row.TvdbEpisodeId).Append(':')
                    .Append(row.ExistingForeignId).Append(':')
                    .Append(row.SeasonNumber).Append(':')
                    .Append(row.EpisodeNumber).Append(':')
                    .Append(row.EpisodeFileId).Append(':')
                    .Append(row.Monitored).Append(':')
                    .Append(row.FileName).Append(':')
                    .Append(row.Status).Append(':')
                    .Append(row.SuggestedImdbId);
            }

            foreach (var entry in imdb.OrderBy(item => item.Tconst))
            {
                buffer.Append('|').Append(entry.Tconst).Append(':')
                    .Append(entry.ParentTconst).Append(':')
                    .Append(entry.SeasonNumber).Append(':')
                    .Append(entry.EpisodeNumber);
            }

            foreach (var link in links.OrderBy(item => item.EpisodeId))
            {
                buffer.Append('|').Append(link.EpisodeId).Append(':')
                    .Append(link.Decision).Append(':').Append(link.ImdbEpisodeId);
            }

            return Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(buffer.ToString())));
        }
    }
}
