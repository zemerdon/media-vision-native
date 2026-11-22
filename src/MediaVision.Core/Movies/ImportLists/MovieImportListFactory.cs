using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation.Results;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider;
using NLog;

namespace MediaVision.Core.Movies.ImportLists
{
    public interface IMovieImportListFactory :
        IProviderFactory<IMovieImportList, MovieImportListDefinition>
    {
        List<IMovieImportList> Enabled(
            bool filterBlockedImportLists = true);
        List<IMovieImportList> AutomaticAddEnabled(
            bool filterBlockedImportLists = true);
    }

    public class MovieImportListFactory :
        ProviderFactory<IMovieImportList, MovieImportListDefinition>,
        IMovieImportListFactory
    {
        private readonly IMovieImportListStatusService _statusService;
        private readonly Logger _logger;

        public MovieImportListFactory(
            IMovieImportListStatusService statusService,
            IMovieImportListRepository providerRepository,
            IEnumerable<IMovieImportList> providers,
            IServiceProvider container,
            IEventAggregator eventAggregator,
            Logger logger)
            : base(
                providerRepository,
                providers,
                container,
                eventAggregator,
                logger)
        {
            _statusService = statusService;
            _logger = logger;
        }

        protected override List<MovieImportListDefinition> Active()
        {
            // External watchlists are excluded; retain saved Movie definitions.
            return new List<MovieImportListDefinition>();
        }

        public override void SetProviderCharacteristics(
            IMovieImportList provider,
            MovieImportListDefinition definition)
        {
            base.SetProviderCharacteristics(provider, definition);
            definition.ListType = provider.ListType;
            definition.MinRefreshInterval = provider.MinRefreshInterval;
        }

        public List<IMovieImportList> Enabled(
            bool filterBlockedImportLists = true)
        {
            var enabled = GetAvailableProviders();

            if (!filterBlockedImportLists)
            {
                return enabled;
            }

            var blocked = _statusService
                .GetBlockedProviders()
                .ToDictionary(status => status.ProviderId, status => status);

            var result = new List<IMovieImportList>();

            foreach (var importList in enabled)
            {
                if (blocked.TryGetValue(
                        importList.Definition.Id,
                        out var status))
                {
                    _logger.Debug(
                        "Temporarily ignoring Movie import list {0} till {1} due to recent failures.",
                        importList.Definition.Name,
                        status.DisabledTill.Value.ToLocalTime());
                    continue;
                }

                result.Add(importList);
            }

            return result;
        }

        public List<IMovieImportList> AutomaticAddEnabled(
            bool filterBlockedImportLists = true)
        {
            return Enabled(filterBlockedImportLists)
                .Where(provider =>
                    ((MovieImportListDefinition)provider.Definition)
                    .EnableAutomaticAdd)
                .ToList();
        }

        public override ValidationResult Test(MovieImportListDefinition definition)
        {
            var result = base.Test(definition);

            if (definition.Id == 0)
            {
                return result;
            }

            if (result == null || result.IsValid)
            {
                _statusService.RecordSuccess(definition.Id);
            }
            else
            {
                _statusService.RecordFailure(definition.Id);
            }

            return result;
        }
    }
}
