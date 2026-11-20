using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation.Results;
using MediaVision.Common.Extensions;
using MediaVision.Core.Download;
using MediaVision.Core.Download.Clients.QBittorrent;
using MediaVision.Core.Download.Clients.Sabnzbd;
using MediaVision.Core.Indexers;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider;
using NLog;

namespace MediaVision.Core.Movies.DownloadClients
{
    public interface IMovieDownloadClientFactory : IProviderFactory<IMovieDownloadClient, MovieDownloadClientDefinition>
    {
        List<IMovieDownloadClient> DownloadHandlingEnabled(bool filterBlockedClients = true);
        MovieDownloadClientDefinition ResolveDownloadClient(int? id, string name);
    }

    public class MovieDownloadClientFactory : ProviderFactory<IMovieDownloadClient, MovieDownloadClientDefinition>, IMovieDownloadClientFactory
    {
        private readonly IMovieDownloadClientStatusService _statusService;
        private readonly Logger _logger;

        public MovieDownloadClientFactory(
            IMovieDownloadClientStatusService statusService,
            IMovieDownloadClientRepository providerRepository,
            IEnumerable<IMovieDownloadClient> providers,
            IServiceProvider container,
            IEventAggregator eventAggregator,
            Logger logger)
            : base(providerRepository, providers, container, eventAggregator, logger)
        {
            _statusService = statusService;
            _logger = logger;
        }

        public override IEnumerable<MovieDownloadClientDefinition> GetDefaultDefinitions()
        {
            foreach (var provider in _providers)
            {
                IProviderConfig settings = provider.GetType().Name switch
                {
                    nameof(Sabnzbd) => new MovieSabnzbdSettings(),
                    nameof(QBittorrent) => new MovieQBittorrentSettings(),
                    _ => throw new InvalidOperationException(
                        $"Movie download-client implementation '{provider.GetType().Name}' does not have a Movie-owned settings contract")
                };

                var definition = new MovieDownloadClientDefinition
                {
                    Name = string.Empty,
                    Implementation = provider.GetType().Name,
                    Settings = settings,
                    Enable = false
                };

                SetProviderCharacteristics(provider, definition);
                yield return definition;
            }
        }

        protected override MovieDownloadClientDefinition PrepareDefinitionForInstance(MovieDownloadClientDefinition definition)
        {
            IProviderConfig transportSettings = definition.Settings switch
            {
                MovieSabnzbdSettings settings => ToTransportSettings(settings),
                MovieQBittorrentSettings settings => ToTransportSettings(settings),
                _ => throw new InvalidOperationException(
                    $"Movie download client '{definition.Name}' uses unsupported settings contract '{definition.Settings?.GetType().Name}'")
            };

            return new MovieDownloadClientDefinition
            {
                Id = definition.Id,
                Name = definition.Name,
                ImplementationName = definition.ImplementationName,
                Implementation = definition.Implementation,
                Settings = transportSettings,
                Enable = definition.Enable,
                Priority = definition.Priority,

                // ProviderFactory sets characteristics on the original definition
                // after creating this instance copy. Determine the runtime protocol
                // from the independent Movie transport settings instead of copying
                // a potentially default (Usenet) protocol from the source model.
                Protocol = transportSettings is QBittorrentSettings
                    ? DownloadProtocol.Torrent
                    : DownloadProtocol.Usenet,
                RemoveCompletedDownloads = definition.RemoveCompletedDownloads,
                RemoveFailedDownloads = definition.RemoveFailedDownloads,
                Tags = new HashSet<int>(definition.Tags),
                Message = definition.Message
            };
        }

        private static SabnzbdSettings ToTransportSettings(MovieSabnzbdSettings settings)
        {
            return new SabnzbdSettings
            {
                Host = settings.Host,
                Port = settings.Port,
                UseSsl = settings.UseSsl,
                UrlBase = settings.UrlBase,
                ApiKey = settings.ApiKey,
                Username = settings.Username,
                Password = settings.Password,
                TvCategory = settings.Category,
                RecentTvPriority = settings.RecentPriority,
                OlderTvPriority = settings.OlderPriority
            };
        }

        private static QBittorrentSettings ToTransportSettings(MovieQBittorrentSettings settings)
        {
            return new QBittorrentSettings
            {
                Host = settings.Host,
                Port = settings.Port,
                UseSsl = settings.UseSsl,
                UrlBase = settings.UrlBase,
                ApiKey = settings.ApiKey,
                Username = settings.Username,
                Password = settings.Password,
                TvCategory = settings.Category,
                TvImportedCategory = settings.ImportedCategory,
                RecentTvPriority = settings.RecentPriority,
                OlderTvPriority = settings.OlderPriority,
                InitialState = settings.InitialState,
                SequentialOrder = settings.SequentialOrder,
                FirstAndLast = settings.FirstAndLast,
                ContentLayout = settings.ContentLayout,
                AddSeriesTags = false
            };
        }

        protected override List<MovieDownloadClientDefinition> Active()
        {
            return base.Active().Where(definition => definition.Enable).ToList();
        }

        public override void SetProviderCharacteristics(IMovieDownloadClient provider, MovieDownloadClientDefinition definition)
        {
            base.SetProviderCharacteristics(provider, definition);
            definition.Protocol = provider.Protocol;
        }

        public List<IMovieDownloadClient> DownloadHandlingEnabled(bool filterBlockedClients = true)
        {
            var enabled = GetAvailableProviders();

            if (!filterBlockedClients)
            {
                return enabled;
            }

            var blocked = _statusService.GetBlockedProviders().ToDictionary(status => status.ProviderId, status => status);
            var result = new List<IMovieDownloadClient>();

            foreach (var client in enabled)
            {
                if (blocked.TryGetValue(client.Definition.Id, out var status))
                {
                    _logger.Debug(
                        "Temporarily ignoring Movie download client {0} till {1} due to recent failures.",
                        client.Definition.Name,
                        status.DisabledTill.Value.ToLocalTime());
                    continue;
                }

                result.Add(client);
            }

            return result;
        }

        public MovieDownloadClientDefinition ResolveDownloadClient(int? id, string name)
        {
            var all = All();
            var byName = name.IsNullOrWhiteSpace() ? null : all.FirstOrDefault(client => client.Name.EqualsIgnoreCase(name));
            var byId = id is > 0 ? all.FirstOrDefault(client => client.Id == id.Value) : null;

            if (id is > 0 && byId == null)
            {
                throw new ResolveDownloadClientException("Movie download client with ID '{0}' could not be found", id.Value);
            }

            if (name.IsNotNullOrWhiteSpace() && byName == null)
            {
                throw new ResolveDownloadClientException("Movie download client with name '{0}' could not be found", name);
            }

            if (byName == null && byId == null)
            {
                return null;
            }

            if (byName != null && byId != null && byName.Id != byId.Id)
            {
                throw new ResolveDownloadClientException(
                    "Movie download client with name '{0}' does not match download client with ID '{1}'",
                    name,
                    id.Value);
            }

            var client = byId ?? byName;

            if (!client.Enable)
            {
                throw new ResolveDownloadClientException("Movie download client '{0}' ({1}) is not enabled", client.Name, id);
            }

            return client;
        }

        public override ValidationResult Test(MovieDownloadClientDefinition definition)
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
