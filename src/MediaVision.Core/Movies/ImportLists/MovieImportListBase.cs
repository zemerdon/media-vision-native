using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation.Results;
using MediaVision.Common.Extensions;
using MediaVision.Core.ImportLists;
using MediaVision.Core.Localization;
using MediaVision.Core.ThingiProvider;
using NLog;

namespace MediaVision.Core.Movies.ImportLists
{
    public abstract class MovieImportListBase<TSettings> : IMovieImportList
        where TSettings : IProviderConfig, new()
    {
        protected readonly IMovieImportListStatusService _importListStatusService;
        protected readonly ILocalizationService _localizationService;
        protected readonly Logger _logger;

        protected MovieImportListBase(
            IMovieImportListStatusService importListStatusService,
            ILocalizationService localizationService,
            Logger logger)
        {
            _importListStatusService = importListStatusService;
            _localizationService = localizationService;
            _logger = logger;
        }

        public abstract string Name { get; }
        public abstract ImportListType ListType { get; }
        public abstract TimeSpan MinRefreshInterval { get; }

        public Type ConfigContract => typeof(TSettings);
        public virtual ProviderMessage Message => null;

        public virtual IEnumerable<ProviderDefinition> DefaultDefinitions
        {
            get
            {
                var config = new TSettings();

                yield return new MovieImportListDefinition
                {
                    Enabled = false,
                    EnableAutomaticAdd = false,
                    MinimumAvailability = MovieStatusType.Released,
                    Implementation = GetType().Name,
                    Settings = config
                };
            }
        }

        public ProviderDefinition Definition { get; set; }

        protected TSettings Settings => (TSettings)Definition.Settings;

        public virtual object RequestAction(
            string action,
            IDictionary<string, string> query)
        {
            return new { };
        }

        public abstract MovieImportListFetchResult Fetch();

        protected IList<MovieImportListItem> CleanupListItems(
            IEnumerable<MovieImportListItem> items)
        {
            var result = items
                .Where(item =>
                    item.ImdbId.IsNotNullOrWhiteSpace() ||
                    item.TmdbId > 0 ||
                    item.Title.IsNotNullOrWhiteSpace())
                .DistinctBy(GetIdentityKey)
                .ToList();

            result.ForEach(item =>
                item.MovieImportListId = Definition.Id);

            return result;
        }

        public ValidationResult Test()
        {
            var failures = new List<ValidationFailure>();

            try
            {
                Test(failures);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Movie import list test aborted due to exception");
                failures.Add(new ValidationFailure(
                    string.Empty,
                    $"Movie import list test was aborted: {ex.Message}"));
            }

            return new ValidationResult(failures);
        }

        protected abstract void Test(List<ValidationFailure> failures);

        private static string GetIdentityKey(MovieImportListItem item)
        {
            var imdb = Parser.Parser.NormalizeImdbId(item.ImdbId);
            if (imdb.IsNotNullOrWhiteSpace())
            {
                return $"imdb:{imdb}";
            }

            if (item.TmdbId > 0)
            {
                return $"tmdb:{item.TmdbId}";
            }

            return $"title:{item.Title?.Trim().ToLowerInvariant()}:{item.Year}";
        }

        public override string ToString()
        {
            return Definition.Name;
        }
    }
}
