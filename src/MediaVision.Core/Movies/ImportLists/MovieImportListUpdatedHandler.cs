using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider.Events;

namespace MediaVision.Core.Movies.ImportLists
{
    public class MovieImportListUpdatedHandler :
        IHandle<ProviderUpdatedEvent<IMovieImportList>>
    {
        private readonly IManageCommandQueue _commandQueueManager;

        public MovieImportListUpdatedHandler(
            IManageCommandQueue commandQueueManager)
        {
            _commandQueueManager = commandQueueManager;
        }

        public void Handle(ProviderUpdatedEvent<IMovieImportList> message)
        {
            _commandQueueManager.Push(
                new MovieImportListSyncCommand(message.Definition.Id));
        }
    }
}
