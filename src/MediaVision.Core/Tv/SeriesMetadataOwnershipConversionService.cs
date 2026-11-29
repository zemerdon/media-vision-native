using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;

namespace MediaVision.Core.Tv
{
    public class SeriesMetadataOwnershipPreview
    {
        public int SeriesId { get; set; }
        public string Title { get; set; }
        public SeriesMetadataSource CurrentSource { get; set; }
        public SeriesMetadataSource TargetSource { get; set; }
        public string ImdbId { get; set; }
        public int TvdbId { get; set; }
        public int ExistingEpisodes { get; set; }
        public int MatchedEpisodes { get; set; }
        public int EpisodesWithFiles { get; set; }
        public string VerificationToken { get; set; }
        public List<string> Blockers { get; set; } = new List<string>();
        public bool CanConvert => Blockers.Count == 0;
    }

    public interface ISeriesMetadataOwnershipConversionService
    {
        SeriesMetadataOwnershipPreview Preview(int seriesId, SeriesMetadataSource targetSource);
        Series Convert(int seriesId, SeriesMetadataSource targetSource, string expectedVerificationToken);
    }

    // Source selection is explicit. Local Series IDs, episode rows, file
    // associations, paths and monitoring settings are not replaced or reset.
    public class SeriesMetadataOwnershipConversionService : ISeriesMetadataOwnershipConversionService
    {
        private readonly ISeriesRepository _repository;
        private readonly IEpisodeService _episodes;
        private readonly ISeriesImdbMetadataLookup _imdb;
        private readonly ITvdbSeriesSearch _tvdbSearch;
        private readonly ISeriesMetadataProviderFactory _providers;
        private readonly ISeriesMetadataPreferencesService _preferences;
        private readonly ISeriesMetadataTitleReviewStore _titleReview;

        public SeriesMetadataOwnershipConversionService(ISeriesRepository repository,
                                                        IEpisodeService episodes,
                                                        ISeriesImdbMetadataLookup imdb,
                                                        ITvdbSeriesSearch tvdbSearch,
                                                        ISeriesMetadataProviderFactory providers,
                                                        ISeriesMetadataPreferencesService preferences,
                                                        ISeriesMetadataTitleReviewStore titleReview)
        {
            _repository = repository;
            _episodes = episodes;
            _imdb = imdb;
            _tvdbSearch = tvdbSearch;
            _providers = providers;
            _preferences = preferences;
            _titleReview = titleReview;
        }

        public SeriesMetadataOwnershipPreview Preview(int seriesId, SeriesMetadataSource targetSource)
        {
            var current = _repository.Get(seriesId);
            var preview = new SeriesMetadataOwnershipPreview
            {
                SeriesId = current.Id,
                Title = current.Title,
                CurrentSource = current.MetadataSource,
                TargetSource = targetSource,
                ImdbId = Parser.Parser.NormalizeImdbId(current.ImdbId?.Trim().ToLowerInvariant()),
                TvdbId = current.TvdbId
            };

            // Show the actual local episode and file inventory even when the
            // target provider is disabled, unreachable or fails verification.
            // An incomplete remote preview must never appear to have no local
            // episodes, and must still fail closed without a verification token.
            List<Episode> existing;
            try
            {
                existing = _episodes.GetEpisodeBySeries(seriesId);
                if (existing == null)
                {
                    preview.Blockers.Add("Existing local episode inventory is unavailable; nothing was changed.");
                    return preview;
                }

                preview.ExistingEpisodes = existing.Count;
                preview.EpisodesWithFiles = existing.Count(e => e.HasFile);
            }
            catch (Exception)
            {
                preview.Blockers.Add("Existing local episode inventory could not be read; nothing was changed.");
                return preview;
            }

            if (current.MetadataSource == targetSource ||
                (targetSource != SeriesMetadataSource.Imdb && targetSource != SeriesMetadataSource.Tvdb))
            {
                preview.Blockers.Add("Select a different supported metadata provider.");
                return preview;
            }

            var prefs = _preferences.Get();
            if ((targetSource == SeriesMetadataSource.Imdb && !prefs.ImdbEnabled) ||
                (targetSource == SeriesMetadataSource.Tvdb && !prefs.TvdbEnabled))
            {
                var providerName = targetSource == SeriesMetadataSource.Tvdb ? "TheTVDB" : "IMDb";
                preview.Blockers.Add($"Enable the target provider ({providerName}) before converting.");
                return preview;
            }

            if (preview.ImdbId == null)
            {
                preview.Blockers.Add("No verified IMDb mapping exists; manual identity matching is required.");
                return preview;
            }

            var imdbOwner = _repository.FindByImdbId(preview.ImdbId);
            if (imdbOwner != null && imdbOwner.Id != seriesId)
            {
                preview.Blockers.Add("A different Series already owns this IMDb identity.");
                return preview;
            }

            try
            {
                var approved = _titleReview.GetApproved(seriesId);
                var imdbTitle = _imdb.GetSeries(preview.ImdbId);
                var title = !string.IsNullOrWhiteSpace(imdbTitle?.PrimaryTitle) ?
                    imdbTitle.PrimaryTitle : imdbTitle?.OriginalTitle;
                var approvedImdb = HasValidApprovedIdentity(
                    approved, current, preview.ImdbId, title, imdbTitle?.StartYear ?? 0);
                if (imdbTitle == null ||
                    (imdbTitle.TitleType != "tvSeries" && imdbTitle.TitleType != "tvMiniSeries") ||
                    (!MatchesIdentity(current.Title, current.Year, title, imdbTitle.StartYear) &&
                     !approvedImdb))
                {
                    preview.Blockers.Add("IMDb title/year is not a verified match for this Series.");
                    return preview;
                }

                if (targetSource == SeriesMetadataSource.Tvdb)
                {
                    var choices = (_tvdbSearch.SearchForNewSeriesByImdbId(preview.ImdbId) ??
                        new List<Series>()).ToList();

                    // A verified alternative title may not be returned by
                    // IMDb-ID TVDb search. Recheck the approved remote name
                    // independently; never fabricate a result from the
                    // locally saved mapping or accept a local TVDb-ID lookup.
                    if (approvedImdb && !choices.Any(item =>
                        item != null && item.TvdbId == approved.TvdbId &&
                        MatchesIdentity(
                            approved.TvdbTitle,
                            approved.TvdbYear,
                            item.Title,
                            item.Year)))
                    {
                        choices.AddRange(_tvdbSearch.SearchForNewSeries(approved.TvdbTitle) ??
                            new List<Series>());
                    }

                    var matching = choices.Where(item =>
                        item != null &&
                        item.TvdbId > 0 &&
                        Parser.Parser.NormalizeImdbId(item.ImdbId?.Trim().ToLowerInvariant()) == preview.ImdbId &&
                        (approvedImdb ?
                            (approved.TvdbId == item.TvdbId &&
                             MatchesIdentity(
                                 approved.TvdbTitle,
                                 approved.TvdbYear,
                                 item.Title,
                                 item.Year)) :
                            MatchesIdentity(current.Title, current.Year, item.Title, item.Year)))
                        .ToList();

                    if (matching == null || matching.Count != 1 ||
                        (current.TvdbId > 0 && matching[0].TvdbId != current.TvdbId))
                    {
                        preview.Blockers.Add("TVDB identity mapping is missing, ambiguous or conflicts with the saved mapping.");
                        return preview;
                    }

                    preview.TvdbId = matching[0].TvdbId;
                    var tvdbOwner = _repository.FindByTvdbId(preview.TvdbId);
                    if (tvdbOwner != null && tvdbOwner.Id != seriesId)
                    {
                        preview.Blockers.Add("A different Series already owns this TVDB identity.");
                        return preview;
                    }
                }

                // Metadata source conversion is identity-only. IMDb and TVDB
                // catalogue different episodes and specials; absence of a
                // local S00 or regular-season episode in either provider MUST
                // NOT veto switching the verified parent Series identity.
                // Bind the token to every original local episode/file snapshot,
                // but never assign, delete or rewrite episode IDs here.
                var incoming = new List<(int SeasonNumber, int EpisodeNumber)>();
                preview.MatchedEpisodes = 0; // Episode reconciliation is separate.

                if (preview.CanConvert)
                {
                    preview.VerificationToken = CreateVerificationToken(
                        current, existing, incoming, targetSource, preview.TvdbId, approved);
                }
            }
            catch (Exception)
            {
                preview.Blockers.Add("Provider identity or episodes could not be verified; nothing was changed.");
            }

            return preview;
        }

        public Series Convert(int seriesId, SeriesMetadataSource targetSource, string expectedVerificationToken)
        {
            var preview = Preview(seriesId, targetSource);
            if (!preview.CanConvert)
            {
                throw new InvalidOperationException(string.Join(" ", preview.Blockers));
            }

            if (string.IsNullOrWhiteSpace(expectedVerificationToken) ||
                !string.Equals(preview.VerificationToken, expectedVerificationToken, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Series or episode state changed since confirmation. Preview again.");
            }

            var original = _repository.Get(seriesId);
            if (original.MetadataSource != preview.CurrentSource ||
                Parser.Parser.NormalizeImdbId(original.ImdbId?.Trim().ToLowerInvariant()) != preview.ImdbId ||
                (original.TvdbId > 0 && original.TvdbId != preview.TvdbId))
            {
                throw new InvalidOperationException("Series changed since verification. Preview again.");
            }

            var localEpisodes = _episodes.GetEpisodeBySeries(seriesId);
            var refreshedToken = CreateVerificationToken(
                original,
                localEpisodes,
                new List<(int SeasonNumber, int EpisodeNumber)>(),
                targetSource,
                preview.TvdbId,
                _titleReview.GetApproved(seriesId));
            if (!string.Equals(refreshedToken, expectedVerificationToken, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Series or episode state changed during verification. Preview again.");
            }

            var targetTvdbId = targetSource == SeriesMetadataSource.Tvdb ? preview.TvdbId : original.TvdbId;
            if (!_repository.TryChangeMetadataSource(original, targetSource, targetTvdbId, localEpisodes))
            {
                throw new InvalidOperationException("Series ownership or settings changed before persistence. Preview again.");
            }

            return original;
        }

        // Bind confirmation to the precise local identity, monitoring, file
        // associations and target episode numbering the user previewed.
        private static string CreateVerificationToken(Series series,
                                                      List<Episode> episodes,
                                                      List<(int SeasonNumber, int EpisodeNumber)> incoming,
                                                      SeriesMetadataSource targetSource,
                                                      int targetTvdbId,
                                                      SeriesMetadataVerifiedTitleMapping approved = null)
        {
            var snapshot = new
            {
                series.Id,
                series.Title,
                series.Year,
                series.MetadataSource,
                series.ImdbId,
                series.TvdbId,
                series.Path,
                series.Monitored,
                series.QualityProfileId,
                TargetSource = targetSource,
                TargetTvdbId = targetTvdbId,
                ApprovedTitleIdentity = approved == null ? null : new
                {
                    approved.ImdbId,
                    approved.TvdbId,
                    approved.LocalTitle,
                    approved.ImdbTitle,
                    approved.TvdbTitle,
                    approved.ImdbYear,
                    approved.TvdbYear
                },
                Episodes = episodes.OrderBy(e => e.Id)
                                   .Select(e => new { e.Id, e.SeriesId, e.SeasonNumber, e.EpisodeNumber, e.EpisodeFileId, e.Monitored })
                                   .ToList(),
                TargetEpisodes = incoming.OrderBy(e => e.SeasonNumber)
                                         .ThenBy(e => e.EpisodeNumber)
                                         .Select(e => new { e.SeasonNumber, e.EpisodeNumber })
                                         .ToList()
            };
            var bytes = System.Text.Encoding.UTF8.GetBytes(Newtonsoft.Json.JsonConvert.SerializeObject(snapshot));
            return System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
        }

        private List<(int SeasonNumber, int EpisodeNumber)> GetTvdbEpisodeKeys(int tvdbId)
        {
            var probe = new Series { TvdbId = tvdbId, MetadataSource = SeriesMetadataSource.Tvdb };
            return _providers.GetProvider(SeriesMetadataSource.Tvdb)
                             .GetSeriesInfo(probe).Item2
                             .Where(e => e.SeasonNumber >= 0 && e.EpisodeNumber > 0)
                             .Select(e => (e.SeasonNumber, e.EpisodeNumber))
                             .ToList();
        }

        private static bool HasValidApprovedIdentity(
            SeriesMetadataVerifiedTitleMapping approved,
            Series local,
            string imdbId,
            string liveImdbTitle,
            int liveImdbYear)
        {
            if (approved == null ||
                approved.SeriesId != local.Id ||
                approved.ImdbId != imdbId ||
                approved.TvdbId <= 0 ||
                (local.TvdbId > 0 && local.TvdbId != approved.TvdbId) ||
                !MatchesIdentity(
                    approved.ImdbTitle,
                    approved.ImdbYear,
                    liveImdbTitle,
                    liveImdbYear))
            {
                return false;
            }

            // An approved alias may be either provider's display title after
            // switching owners, but it cannot authorize an unrelated new title.
            return MatchesIdentity(local.Title, local.Year, approved.LocalTitle, local.Year) ||
                   MatchesIdentity(local.Title, local.Year, approved.ImdbTitle, approved.ImdbYear) ||
                   MatchesIdentity(local.Title, local.Year, approved.TvdbTitle, approved.TvdbYear);
        }

        private static bool MatchesIdentity(string title, int year, string targetTitle, int targetYear)
        {
            return !string.IsNullOrWhiteSpace(targetTitle) &&
                   Parser.Parser.CleanSeriesTitle(title) == Parser.Parser.CleanSeriesTitle(targetTitle) &&
                   (year <= 0 || targetYear <= 0 || year == targetYear);
        }
    }
}
