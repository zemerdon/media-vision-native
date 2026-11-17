using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation.Results;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider;
using NLog;

namespace MediaVision.Core.Movies.Notifications
{
    public interface IMovieNotificationFactory :
        IProviderFactory<IMovieNotification, MovieNotificationDefinition>
    {
        List<IMovieNotification> OnGrabEnabled(bool filterBlocked = true);
        List<IMovieNotification> OnDownloadEnabled(bool filterBlocked = true);
        List<IMovieNotification> OnRenameEnabled(bool filterBlocked = true);
        List<IMovieNotification> OnMovieAddedEnabled(bool filterBlocked = true);
        List<IMovieNotification> OnMovieDeleteEnabled(bool filterBlocked = true);
        List<IMovieNotification> OnMovieFileDeleteEnabled(bool filterBlocked = true);
        List<IMovieNotification> OnHealthIssueEnabled(bool filterBlocked = true);
        List<IMovieNotification> OnHealthRestoredEnabled(bool filterBlocked = true);
        List<IMovieNotification> OnApplicationUpdateEnabled(bool filterBlocked = true);
    }

    public class MovieNotificationFactory :
        ProviderFactory<IMovieNotification, MovieNotificationDefinition>,
        IMovieNotificationFactory
    {
        private readonly IMovieNotificationStatusService _statusService;
        private readonly Logger _logger;

        public MovieNotificationFactory(
            IMovieNotificationStatusService statusService,
            IMovieNotificationRepository providerRepository,
            IEnumerable<IMovieNotification> providers,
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

        protected override List<MovieNotificationDefinition> Active()
        {
            // External Connect notifications excluded; keep saved Movie definitions.
            return new List<MovieNotificationDefinition>();
        }

        public List<IMovieNotification> OnGrabEnabled(bool filterBlocked = true)
        {
            return Filter(
                provider => ((MovieNotificationDefinition)provider.Definition).OnGrab,
                filterBlocked);
        }

        public List<IMovieNotification> OnDownloadEnabled(bool filterBlocked = true)
        {
            return Filter(
                provider => ((MovieNotificationDefinition)provider.Definition).OnDownload,
                filterBlocked);
        }

        public List<IMovieNotification> OnRenameEnabled(bool filterBlocked = true)
        {
            return Filter(
                provider => ((MovieNotificationDefinition)provider.Definition).OnRename,
                filterBlocked);
        }

        public List<IMovieNotification> OnMovieAddedEnabled(bool filterBlocked = true)
        {
            return Filter(
                provider => ((MovieNotificationDefinition)provider.Definition).OnMovieAdded,
                filterBlocked);
        }

        public List<IMovieNotification> OnMovieDeleteEnabled(bool filterBlocked = true)
        {
            return Filter(
                provider => ((MovieNotificationDefinition)provider.Definition).OnMovieDelete,
                filterBlocked);
        }

        public List<IMovieNotification> OnMovieFileDeleteEnabled(bool filterBlocked = true)
        {
            return Filter(
                provider => ((MovieNotificationDefinition)provider.Definition).OnMovieFileDelete,
                filterBlocked);
        }

        public List<IMovieNotification> OnHealthIssueEnabled(bool filterBlocked = true)
        {
            return Filter(
                provider => ((MovieNotificationDefinition)provider.Definition).OnHealthIssue,
                filterBlocked);
        }

        public List<IMovieNotification> OnHealthRestoredEnabled(bool filterBlocked = true)
        {
            return Filter(
                provider => ((MovieNotificationDefinition)provider.Definition).OnHealthRestored,
                filterBlocked);
        }

        public List<IMovieNotification> OnApplicationUpdateEnabled(bool filterBlocked = true)
        {
            return Filter(
                provider => ((MovieNotificationDefinition)provider.Definition).OnApplicationUpdate,
                filterBlocked);
        }

        public override void SetProviderCharacteristics(
            IMovieNotification provider,
            MovieNotificationDefinition definition)
        {
            base.SetProviderCharacteristics(provider, definition);

            definition.SupportsOnGrab = provider.SupportsOnGrab;
            definition.SupportsOnDownload = provider.SupportsOnDownload;
            definition.SupportsOnUpgrade = provider.SupportsOnUpgrade;
            definition.SupportsOnRename = provider.SupportsOnRename;
            definition.SupportsOnMovieAdded = provider.SupportsOnMovieAdded;
            definition.SupportsOnMovieDelete = provider.SupportsOnMovieDelete;
            definition.SupportsOnMovieFileDelete = provider.SupportsOnMovieFileDelete;
            definition.SupportsOnMovieFileDeleteForUpgrade =
                provider.SupportsOnMovieFileDeleteForUpgrade;
            definition.SupportsOnHealthIssue = provider.SupportsOnHealthIssue;
            definition.SupportsOnHealthRestored = provider.SupportsOnHealthRestored;
            definition.SupportsOnApplicationUpdate = provider.SupportsOnApplicationUpdate;
        }

        public override ValidationResult Test(MovieNotificationDefinition definition)
        {
            var result = base.Test(definition);

            if (definition.Id <= 0)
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

        private List<IMovieNotification> Filter(
            Func<IMovieNotification, bool> predicate,
            bool filterBlocked)
        {
            var providers = GetAvailableProviders().Where(predicate);

            if (!filterBlocked)
            {
                return providers.ToList();
            }

            var blocked = _statusService
                .GetBlockedProviders()
                .ToDictionary(status => status.ProviderId, status => status);

            return providers
                .Where(provider =>
                {
                    if (!blocked.TryGetValue(
                            provider.Definition.Id,
                            out var status))
                    {
                        return true;
                    }

                    _logger.Debug(
                        "Temporarily ignoring Movie notification {0} till {1} due to recent failures.",
                        provider.Definition.Name,
                        status.DisabledTill.Value.ToLocalTime());
                    return false;
                })
                .ToList();
        }
    }
}
