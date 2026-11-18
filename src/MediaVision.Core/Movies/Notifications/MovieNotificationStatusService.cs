using System;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider.Status;
using NLog;

namespace MediaVision.Core.Movies.Notifications
{
    public interface IMovieNotificationStatusService :
        IProviderStatusServiceBase<MovieNotificationStatus>
    {
    }

    public class MovieNotificationStatusService :
        ProviderStatusServiceBase<IMovieNotification, MovieNotificationStatus>,
        IMovieNotificationStatusService
    {
        public MovieNotificationStatusService(
            IMovieNotificationStatusRepository providerStatusRepository,
            IEventAggregator eventAggregator,
            IRuntimeInfo runtimeInfo,
            Logger logger)
            : base(providerStatusRepository, eventAggregator, runtimeInfo, logger)
        {
            MinimumTimeSinceInitialFailure = TimeSpan.FromMinutes(5);
            MaximumEscalationLevel = 5;
        }
    }
}
