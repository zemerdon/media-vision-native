using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Movies.AutoTagging;
using MediaVision.Core.Movies.Collections;
using MediaVision.Core.Movies.DownloadClients;
using MediaVision.Core.Movies.ImportLists;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Core.Movies.Notifications;
using MediaVision.Core.Movies.Profiles.Delay;
using MediaVision.Core.Movies.Profiles.Releases;

namespace MediaVision.Core.Movies.Tags
{
    public interface IMovieTagService
    {
        MovieTag GetTag(int tagId);
        MovieTag GetTag(string tag);
        List<MovieTag> GetTags(IEnumerable<int> ids);
        MovieTagDetails Details(int tagId);
        List<MovieTagDetails> Details();
        List<MovieTag> All();
        MovieTag Add(MovieTag tag);
        MovieTag Update(MovieTag tag);
        void Delete(int tagId);
    }

    public class MovieTagService : IMovieTagService
    {
        private readonly IMovieTagRepository _repository;
        private readonly IEventAggregator _eventAggregator;
        private readonly IMovieService _movieService;
        private readonly IMovieIndexerFactory _indexerFactory;
        private readonly IMovieDownloadClientFactory _downloadClientFactory;
        private readonly IMovieImportListFactory _importListFactory;
        private readonly IMovieNotificationFactory _notificationFactory;
        private readonly IMovieDelayProfileService _delayProfileService;
        private readonly IMovieReleaseProfileService _releaseProfileService;
        private readonly IMovieAutoTaggingService _autoTaggingService;
        private readonly IMovieCollectionService _collectionService;

        public MovieTagService(
            IMovieTagRepository repository,
            IEventAggregator eventAggregator,
            IMovieService movieService,
            IMovieIndexerFactory indexerFactory,
            IMovieDownloadClientFactory downloadClientFactory,
            IMovieImportListFactory importListFactory,
            IMovieNotificationFactory notificationFactory,
            IMovieDelayProfileService delayProfileService,
            IMovieReleaseProfileService releaseProfileService,
            IMovieAutoTaggingService autoTaggingService,
            IMovieCollectionService collectionService)
        {
            _repository = repository;
            _eventAggregator = eventAggregator;
            _movieService = movieService;
            _indexerFactory = indexerFactory;
            _downloadClientFactory = downloadClientFactory;
            _importListFactory = importListFactory;
            _notificationFactory = notificationFactory;
            _delayProfileService = delayProfileService;
            _releaseProfileService = releaseProfileService;
            _autoTaggingService = autoTaggingService;
            _collectionService = collectionService;
        }

        public MovieTag GetTag(int tagId)
        {
            return _repository.Get(tagId);
        }

        public MovieTag GetTag(string tag)
        {
            return tag.All(char.IsDigit)
                ? _repository.Get(int.Parse(tag))
                : _repository.GetByLabel(tag);
        }

        public List<MovieTag> GetTags(IEnumerable<int> ids)
        {
            return _repository.Get(ids).ToList();
        }

        public MovieTagDetails Details(int tagId)
        {
            var tag = GetTag(tagId);

            return new MovieTagDetails
            {
                Id = tagId,
                Label = tag.Label,
                MovieIds = _movieService.AllForTag(tagId).Select(movie => movie.Id).ToList(),
                IndexerIds = _indexerFactory.AllForTag(tagId).Select(provider => provider.Id).ToList(),
                DownloadClientIds = _downloadClientFactory.AllForTag(tagId).Select(provider => provider.Id).ToList(),
                ImportListIds = _importListFactory.AllForTag(tagId).Select(provider => provider.Id).ToList(),
                NotificationIds = _notificationFactory.AllForTag(tagId).Select(provider => provider.Id).ToList(),
                DelayProfileIds = _delayProfileService.AllForTag(tagId).Select(profile => profile.Id).ToList(),
                ReleaseProfileIds = _releaseProfileService.AllForTag(tagId).Select(profile => profile.Id).ToList(),
                AutoTaggingIds = _autoTaggingService.AllForTag(tagId).Select(autoTag => autoTag.Id).ToList(),
                CollectionIds = _collectionService.AllForTag(tagId).Select(collection => collection.Id).ToList()
            };
        }

        public List<MovieTagDetails> Details()
        {
            return All().Select(tag => Details(tag.Id)).ToList();
        }

        public List<MovieTag> All()
        {
            return _repository.All().OrderBy(tag => tag.Label).ToList();
        }

        public MovieTag Add(MovieTag tag)
        {
            var existingTag = _repository.FindByLabel(tag.Label);
            if (existingTag != null)
            {
                return existingTag;
            }

            tag.Label = tag.Label.ToLowerInvariant();
            _repository.Insert(tag);
            _eventAggregator.PublishEvent(new MovieTagsUpdatedEvent());
            return tag;
        }

        public MovieTag Update(MovieTag tag)
        {
            tag.Label = tag.Label.ToLowerInvariant();
            _repository.Update(tag);
            _eventAggregator.PublishEvent(new MovieTagsUpdatedEvent());
            return tag;
        }

        public void Delete(int tagId)
        {
            var details = Details(tagId);
            if (details.InUse)
            {
                throw new ModelConflictException(
                    typeof(MovieTag),
                    tagId,
                    $"'{details.Label}' cannot be deleted since it's still in use");
            }

            _repository.Delete(tagId);
            _eventAggregator.PublishEvent(new MovieTagsUpdatedEvent());
        }
    }
}
