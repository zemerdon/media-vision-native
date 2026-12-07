using System;
using System.Collections.Generic;
using FluentValidation.Results;
using MediaVision.Core.Notifications;
using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.Movies.Notifications
{
    public abstract class MovieNotificationBase<TSettings> : IMovieNotification
        where TSettings : NotificationSettingsBase<TSettings>, new()
    {
        public abstract string Name { get; }
        public abstract string Link { get; }

        public Type ConfigContract => typeof(TSettings);
        public virtual ProviderMessage Message => null;
        public IEnumerable<ProviderDefinition> DefaultDefinitions => new List<ProviderDefinition>();
        public ProviderDefinition Definition { get; set; }

        protected TSettings Settings => (TSettings)Definition.Settings;

        public abstract ValidationResult Test();

        public virtual void OnGrab(MovieGrabMessage message)
        {
        }

        public virtual void OnDownload(MovieDownloadMessage message)
        {
        }

        public virtual void OnRename(MovieRenameMessage message)
        {
        }

        public virtual void OnMovieAdded(Movie movie)
        {
        }

        public virtual void OnMovieDelete(MovieDeleteMessage message)
        {
        }

        public virtual void OnMovieFileDelete(MovieFileDeleteMessage message)
        {
        }

        public virtual void OnHealthIssue(HealthCheck.HealthCheck healthCheck)
        {
        }

        public virtual void OnHealthRestored(HealthCheck.HealthCheck previousCheck)
        {
        }

        public virtual void OnApplicationUpdate(ApplicationUpdateMessage updateMessage)
        {
        }

        public bool SupportsOnGrab => HasConcreteImplementation(nameof(OnGrab));
        public bool SupportsOnDownload => HasConcreteImplementation(nameof(OnDownload));
        public bool SupportsOnUpgrade => SupportsOnDownload;
        public bool SupportsOnRename => HasConcreteImplementation(nameof(OnRename));
        public bool SupportsOnMovieAdded => HasConcreteImplementation(nameof(OnMovieAdded));
        public bool SupportsOnMovieDelete => HasConcreteImplementation(nameof(OnMovieDelete));
        public bool SupportsOnMovieFileDelete => HasConcreteImplementation(nameof(OnMovieFileDelete));
        public bool SupportsOnMovieFileDeleteForUpgrade => SupportsOnMovieFileDelete;
        public bool SupportsOnHealthIssue => HasConcreteImplementation(nameof(OnHealthIssue));
        public bool SupportsOnHealthRestored => HasConcreteImplementation(nameof(OnHealthRestored));
        public bool SupportsOnApplicationUpdate => HasConcreteImplementation(nameof(OnApplicationUpdate));

        public virtual object RequestAction(
            string action,
            IDictionary<string, string> query)
        {
            return null;
        }

        private bool HasConcreteImplementation(string methodName)
        {
            var method = GetType().GetMethod(methodName);

            if (method == null)
            {
                throw new MissingMethodException(GetType().Name, methodName);
            }

            return method.DeclaringType != typeof(MovieNotificationBase<TSettings>);
        }
    }
}
