using System;
using System.Collections.Generic;
using FluentValidation.Results;
using MediaVision.Common.Extensions;
using MediaVision.Core.ImportLists;
using MediaVision.Core.Localization;
using NLog;

namespace MediaVision.Core.Movies.ImportLists.Custom
{
    public class MovieCustomImportList :
        MovieImportListBase<MovieCustomImportListSettings>
    {
        private readonly IMovieCustomImportListProxy _proxy;

        public MovieCustomImportList(
            IMovieCustomImportListProxy proxy,
            IMovieImportListStatusService importListStatusService,
            ILocalizationService localizationService,
            Logger logger)
            : base(importListStatusService, localizationService, logger)
        {
            _proxy = proxy;
        }

        public override string Name =>
            _localizationService.GetLocalizedString(
                "ImportListsCustomListSettingsName");

        public override TimeSpan MinRefreshInterval => TimeSpan.FromHours(6);

        public override ImportListType ListType => ImportListType.Advanced;

        public override MovieImportListFetchResult Fetch()
        {
            var movies = new List<MovieImportListItem>();
            var anyFailure = false;

            try
            {
                foreach (var item in _proxy.GetMovies(Settings))
                {
                    var imdbId = item.ImdbId.IsNullOrWhiteSpace()
                        ? null
                        : MediaVision.Core.Parser.Parser.NormalizeImdbId(
                            item.ImdbId.Trim().ToLowerInvariant());

                    movies.Add(new MovieImportListItem
                    {
                        Title = item.Title.IsNullOrWhiteSpace()
                            ? imdbId.IsNotNullOrWhiteSpace()
                                ? imdbId
                                : item.TmdbId > 0
                                    ? $"TmdbId: {item.TmdbId}"
                                    : "Unknown Movie"
                            : item.Title,
                        Year = item.Year,
                        TmdbId = item.TmdbId,
                        ImdbId = imdbId,
                        ReleaseDate = item.ReleaseDate
                    });
                }

                _importListStatusService.RecordSuccess(Definition.Id);
            }
            catch (Exception ex)
            {
                anyFailure = true;
                _logger.Debug(
                    ex,
                    "Failed to fetch data for Movie import list {0} ({1})",
                    Definition.Name,
                    Name);
                _importListStatusService.RecordFailure(Definition.Id);
            }

            return new MovieImportListFetchResult(
                CleanupListItems(movies),
                anyFailure);
        }

        protected override void Test(List<ValidationFailure> failures)
        {
            failures.AddIfNotNull(_proxy.Test(Settings));
        }
    }
}
