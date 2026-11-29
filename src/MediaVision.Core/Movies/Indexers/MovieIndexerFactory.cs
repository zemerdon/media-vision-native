using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation.Results;
using MediaVision.Common.Extensions;
using MediaVision.Core.Indexers;
using MediaVision.Core.Indexers.FileList;
using MediaVision.Core.Indexers.HDBits;
using MediaVision.Core.Indexers.Newznab;
using MediaVision.Core.Indexers.Torznab;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider;
using NLog;

namespace MediaVision.Core.Movies.Indexers
{
    public interface IMovieIndexerFactory : IProviderFactory<IMovieIndexer, MovieIndexerDefinition>
    {
        List<IMovieIndexer> RssEnabled(bool filterBlockedIndexers = true);
        List<IMovieIndexer> AutomaticSearchEnabled(bool filterBlockedIndexers = true);
        List<IMovieIndexer> InteractiveSearchEnabled(bool filterBlockedIndexers = true);
        MovieIndexerDefinition FindByName(string name);
        MovieIndexerDefinition ResolveIndexer(int? id, string name);
    }

    public class MovieIndexerFactory : ProviderFactory<IMovieIndexer, MovieIndexerDefinition>, IMovieIndexerFactory
    {
        private readonly IMovieIndexerRepository _movieIndexerRepository;
        private readonly IMovieIndexerStatusService _movieIndexerStatusService;
        private readonly Logger _logger;

        public MovieIndexerFactory(
            IMovieIndexerStatusService movieIndexerStatusService,
            IMovieIndexerRepository providerRepository,
            IEnumerable<IMovieIndexer> providers,
            IServiceProvider container,
            IEventAggregator eventAggregator,
            Logger logger)
            : base(providerRepository, providers, container, eventAggregator, logger)
        {
            _movieIndexerRepository = providerRepository;
            _movieIndexerStatusService = movieIndexerStatusService;
            _logger = logger;
        }

        public override IEnumerable<MovieIndexerDefinition> GetDefaultDefinitions()
        {
            foreach (var provider in _providers)
            {
                IProviderConfig settings = provider.GetType().Name switch
                {
                    nameof(Newznab) => new MovieNewznabSettings(),
                    nameof(Torznab) => new MovieTorznabSettings(),
                    nameof(HDBits) => new MovieHDBitsSettings(),
                    nameof(FileList) => new MovieFileListSettings(),
                    _ => throw new InvalidOperationException(
                        $"Movie indexer implementation '{provider.GetType().Name}' does not have a Movie-owned settings contract")
                };

                var definition = new MovieIndexerDefinition
                {
                    Name = string.Empty,
                    Implementation = provider.GetType().Name,
                    Settings = settings,
                    EnableRss = false,
                    EnableAutomaticSearch = false,
                    EnableInteractiveSearch = false
                };

                SetProviderCharacteristics(provider, definition);
                yield return definition;
            }
        }

        protected override MovieIndexerDefinition PrepareDefinitionForInstance(MovieIndexerDefinition definition)
        {
            IProviderConfig transportSettings = definition.Settings switch
            {
                MovieTorznabSettings settings => ToTransportSettings(settings),
                MovieNewznabSettings settings => ToTransportSettings(settings),
                MovieHDBitsSettings settings => ToTransportSettings(settings),
                MovieFileListSettings settings => ToTransportSettings(settings),
                _ => throw new InvalidOperationException(
                    $"Movie indexer '{definition.Name}' uses unsupported settings contract '{definition.Settings?.GetType().Name}'")
            };

            return new MovieIndexerDefinition
            {
                Id = definition.Id,
                Name = definition.Name,
                ImplementationName = definition.ImplementationName,
                Implementation = definition.Implementation,
                Settings = transportSettings,
                EnableRss = definition.EnableRss,
                EnableAutomaticSearch = definition.EnableAutomaticSearch,
                EnableInteractiveSearch = definition.EnableInteractiveSearch,
                DownloadClientId = definition.DownloadClientId,
                Priority = definition.Priority,
                Protocol = definition.Protocol,
                SupportsRss = definition.SupportsRss,
                SupportsSearch = definition.SupportsSearch,
                Tags = new HashSet<int>(definition.Tags),
                Message = definition.Message,
                Status = definition.Status
            };
        }

        private static FileListSettings ToTransportSettings(MovieFileListSettings settings)
        {
            return new FileListSettings
            {
                BaseUrl = settings.BaseUrl,
                Username = settings.Username,
                Passkey = settings.Passkey,
                Categories = settings.Categories,
                AnimeCategories = settings.AnimeCategories,
                MinimumSeeders = settings.MinimumSeeders,
                SeedCriteria = settings.SeedCriteria,
                RejectBlocklistedTorrentHashesWhileGrabbing = settings.RejectBlocklistedTorrentHashesWhileGrabbing,
                RejectTorrentFilesWithBlockedExtensionsWhileGrabbing = settings.RejectTorrentFilesWithBlockedExtensionsWhileGrabbing,
                MultiLanguages = settings.MultiLanguages,
                FailDownloads = settings.FailDownloads
            };
        }

        private static HDBitsSettings ToTransportSettings(MovieHDBitsSettings settings)
        {
            return new HDBitsSettings
            {
                BaseUrl = settings.BaseUrl,
                Username = settings.Username,
                ApiKey = settings.ApiKey,
                Categories = settings.Categories,
                Codecs = settings.Codecs,
                Mediums = settings.Mediums,
                MinimumSeeders = settings.MinimumSeeders,
                SeedCriteria = settings.SeedCriteria,
                RejectBlocklistedTorrentHashesWhileGrabbing = settings.RejectBlocklistedTorrentHashesWhileGrabbing,
                RejectTorrentFilesWithBlockedExtensionsWhileGrabbing = settings.RejectTorrentFilesWithBlockedExtensionsWhileGrabbing,
                MultiLanguages = settings.MultiLanguages,
                FailDownloads = settings.FailDownloads
            };
        }

        private static NewznabSettings ToTransportSettings(MovieNewznabSettings settings)
        {
            return new NewznabSettings
            {
                BaseUrl = settings.BaseUrl,
                ApiPath = settings.ApiPath,
                ApiKey = settings.ApiKey,
                Categories = settings.Categories,
                AnimeCategories = Array.Empty<int>(),
                AnimeStandardFormatSearch = false,
                AdditionalParameters = settings.AdditionalParameters,
                MultiLanguages = settings.MultiLanguages,
                FailDownloads = settings.FailDownloads
            };
        }

        private static TorznabSettings ToTransportSettings(MovieTorznabSettings settings)
        {
            return new TorznabSettings
            {
                BaseUrl = settings.BaseUrl,
                ApiPath = settings.ApiPath,
                ApiKey = settings.ApiKey,
                Categories = settings.Categories,
                AnimeCategories = Array.Empty<int>(),
                AnimeStandardFormatSearch = false,
                AdditionalParameters = settings.AdditionalParameters,
                MultiLanguages = settings.MultiLanguages,
                FailDownloads = settings.FailDownloads,
                MinimumSeeders = settings.MinimumSeeders,
                SeedCriteria = settings.SeedCriteria,
                RejectBlocklistedTorrentHashesWhileGrabbing = settings.RejectBlocklistedTorrentHashesWhileGrabbing,
                RejectTorrentFilesWithBlockedExtensionsWhileGrabbing = settings.RejectTorrentFilesWithBlockedExtensionsWhileGrabbing
            };
        }

        protected override List<MovieIndexerDefinition> Active()
        {
            return base.Active().Where(definition => definition.Enable).ToList();
        }

        public override void SetProviderCharacteristics(IMovieIndexer provider, MovieIndexerDefinition definition)
        {
            base.SetProviderCharacteristics(provider, definition);
            definition.Protocol = provider.Protocol;
            definition.SupportsRss = provider.SupportsRss;
            definition.SupportsSearch = provider.SupportsSearch;
        }

        public List<IMovieIndexer> RssEnabled(bool filterBlockedIndexers = true)
        {
            return GetEnabled(indexer => ((MovieIndexerDefinition)indexer.Definition).EnableRss, filterBlockedIndexers);
        }

        public List<IMovieIndexer> AutomaticSearchEnabled(bool filterBlockedIndexers = true)
        {
            return GetEnabled(indexer => ((MovieIndexerDefinition)indexer.Definition).EnableAutomaticSearch, filterBlockedIndexers);
        }

        public List<IMovieIndexer> InteractiveSearchEnabled(bool filterBlockedIndexers = true)
        {
            return GetEnabled(indexer => ((MovieIndexerDefinition)indexer.Definition).EnableInteractiveSearch, filterBlockedIndexers);
        }

        public MovieIndexerDefinition FindByName(string name)
        {
            return _movieIndexerRepository.FindByName(name);
        }

        public MovieIndexerDefinition ResolveIndexer(int? id, string name)
        {
            var all = All();
            var byName = name.IsNullOrWhiteSpace() ? null : all.FirstOrDefault(indexer => indexer.Name.EqualsIgnoreCase(name));
            var byId = id is > 0 ? all.FirstOrDefault(indexer => indexer.Id == id.Value) : null;

            if (id is > 0 && byId == null)
            {
                throw new ResolveIndexerException("Movie indexer with ID '{0}' could not be found", id.Value);
            }

            if (name.IsNotNullOrWhiteSpace() && byName == null)
            {
                throw new ResolveIndexerException("Movie indexer with name '{0}' could not be found", name);
            }

            if (byName == null && byId == null)
            {
                return null;
            }

            if (byName != null && byId != null && byName.Id != byId.Id)
            {
                throw new ResolveIndexerException("Movie indexer with name '{0}' does not match indexer with ID '{1}'", name, id.Value);
            }

            return byId ?? byName;
        }

        public override ValidationResult Test(MovieIndexerDefinition definition)
        {
            var result = base.Test(definition);

            if (definition.Id == 0)
            {
                return result;
            }

            if (result == null || result.IsValid)
            {
                _movieIndexerStatusService.RecordSuccess(definition.Id);
            }
            else
            {
                _movieIndexerStatusService.RecordFailure(definition.Id);
            }

            return result;
        }

        private List<IMovieIndexer> GetEnabled(Func<IMovieIndexer, bool> predicate, bool filterBlockedIndexers)
        {
            var enabled = GetAvailableProviders().Where(predicate);

            if (!filterBlockedIndexers)
            {
                return enabled.ToList();
            }

            var blocked = _movieIndexerStatusService.GetBlockedProviders().ToDictionary(status => status.ProviderId, status => status);
            var result = new List<IMovieIndexer>();

            foreach (var indexer in enabled)
            {
                if (blocked.TryGetValue(indexer.Definition.Id, out var status))
                {
                    _logger.Debug("Temporarily ignoring Movie indexer {0} till {1} due to recent failures.",
                        indexer.Definition.Name,
                        status.DisabledTill.Value.ToLocalTime());
                    continue;
                }

                result.Add(indexer);
            }

            return result;
        }
    }
}
