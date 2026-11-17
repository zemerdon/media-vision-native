using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Cache;
using MediaVision.Common.Extensions;
using MediaVision.Core.Download;
using MediaVision.Core.Download.Clients;
using MediaVision.Core.Indexers;
using MediaVision.Core.Movies.Indexers;
using NLog;

namespace MediaVision.Core.Movies.DownloadClients
{
    public interface IMovieProvideDownloadClient
    {
        IMovieDownloadClient GetDownloadClient(
            DownloadProtocol protocol,
            int indexerId = 0,
            bool filterBlockedClients = false,
            HashSet<int> tags = null);
        IEnumerable<IMovieDownloadClient> GetDownloadClients(bool filterBlockedClients = false);
        IEnumerable<IMovieDownloadClient> GetDownloadClients(
            DownloadProtocol protocol,
            int indexerId = 0,
            bool filterBlockedClients = false,
            HashSet<int> tags = null);
        IMovieDownloadClient Get(int id);
        void ReportSuccessfulDownloadClient(DownloadProtocol protocol, int downloadClientId);
    }

    public class MovieDownloadClientProvider : IMovieProvideDownloadClient
    {
        private readonly IMovieDownloadClientFactory _factory;
        private readonly IMovieDownloadClientStatusService _statusService;
        private readonly IMovieIndexerFactory _indexerFactory;
        private readonly ICached<int> _lastUsedDownloadClient;
        private readonly Logger _logger;

        public MovieDownloadClientProvider(
            IMovieDownloadClientFactory factory,
            IMovieDownloadClientStatusService statusService,
            IMovieIndexerFactory indexerFactory,
            ICacheManager cacheManager,
            Logger logger)
        {
            _factory = factory;
            _statusService = statusService;
            _indexerFactory = indexerFactory;
            _lastUsedDownloadClient = cacheManager.GetCache<int>(GetType(), "lastMovieDownloadClientId");
            _logger = logger;
        }

        public IMovieDownloadClient GetDownloadClient(
            DownloadProtocol protocol,
            int indexerId = 0,
            bool filterBlockedClients = false,
            HashSet<int> tags = null)
        {
            var available = GetDownloadClients(
                    protocol,
                    indexerId,
                    filterBlockedClients,
                    tags)
                .ToList();

            if (available.Empty())
            {
                return null;
            }

            available = available
                .GroupBy(client => ((MovieDownloadClientDefinition)client.Definition).Priority)
                .OrderBy(group => group.Key)
                .First()
                .OrderBy(client => client.Definition.Id)
                .ToList();

            var lastId = _lastUsedDownloadClient.Find(protocol.ToString());
            var provider = available.FirstOrDefault(client => client.Definition.Id > lastId) ?? available.First();
            _lastUsedDownloadClient.Set(protocol.ToString(), provider.Definition.Id);
            return provider;
        }

        public IEnumerable<IMovieDownloadClient> GetDownloadClients(bool filterBlockedClients = false)
        {
            var clients = _factory.GetAvailableProviders();

            if (!filterBlockedClients)
            {
                return clients;
            }

            return FilterBlocked(clients).ToList();
        }

        public IEnumerable<IMovieDownloadClient> GetDownloadClients(
            DownloadProtocol protocol,
            int indexerId = 0,
            bool filterBlockedClients = false,
            HashSet<int> tags = null)
        {
            tags ??= new HashSet<int>();

            var clients = _factory.GetAvailableProviders()
                .Where(client => client.Protocol == protocol)
                .ToList();

            if (clients.Empty())
            {
                return Enumerable.Empty<IMovieDownloadClient>();
            }

            var matchingTaggedClients = clients
                .Where(client => client.Definition.Tags.Intersect(tags).Any())
                .ToList();

            clients = matchingTaggedClients.Any()
                ? matchingTaggedClients
                : clients.Where(client => client.Definition.Tags.Count == 0).ToList();

            if (clients.Empty())
            {
                throw new DownloadClientUnavailableException(
                    $"No Movie download client was found without tags or a matching Movie tag for {protocol}");
            }

            if (indexerId > 0)
            {
                var indexer = _indexerFactory.Find(indexerId);
                if (indexer is { DownloadClientId: > 0 })
                {
                    var selected = clients.SingleOrDefault(client => client.Definition.Id == indexer.DownloadClientId);
                    if (selected == null)
                    {
                        throw new DownloadClientUnavailableException(
                            $"Movie indexer specified download client does not exist for {indexer.Name}");
                    }

                    if (filterBlockedClients &&
                        _statusService.GetBlockedProviders().Any(status => status.ProviderId == selected.Definition.Id))
                    {
                        throw new DownloadClientUnavailableException(
                            $"Movie indexer specified download client is not available due to recent failures for {indexer.Name}");
                    }

                    return [selected];
                }
            }

            var ordered = clients
                .OrderBy(client => ((MovieDownloadClientDefinition)client.Definition).Priority)
                .ThenBy(client => client.Definition.Id)
                .ToList();

            var unblocked = FilterBlocked(ordered).ToList();
            if (unblocked.Any())
            {
                return unblocked;
            }

            if (filterBlockedClients)
            {
                throw new DownloadClientUnavailableException($"All Movie download clients for {protocol} are not available");
            }

            // Match the reference retry behavior only when no healthy Movie client exists.
            _logger.Trace("No non-blocked Movie download client available, retrying a blocked one.");
            return ordered;
        }

        public IMovieDownloadClient Get(int id)
        {
            var client = _factory.GetAvailableProviders()
                .SingleOrDefault(provider => provider.Definition.Id == id);

            if (client == null)
            {
                throw new DownloadClientUnavailableException(
                    $"Movie download client with ID '{id}' is not enabled or available");
            }

            return client;
        }

        public void ReportSuccessfulDownloadClient(DownloadProtocol protocol, int downloadClientId)
        {
            _lastUsedDownloadClient.Set(protocol.ToString(), downloadClientId);
        }

        private IEnumerable<IMovieDownloadClient> FilterBlocked(IEnumerable<IMovieDownloadClient> clients)
        {
            var blocked = _statusService.GetBlockedProviders().ToDictionary(status => status.ProviderId, status => status);

            foreach (var client in clients)
            {
                if (blocked.TryGetValue(client.Definition.Id, out var status))
                {
                    _logger.Debug(
                        "Temporarily ignoring Movie download client {0} till {1} due to recent failures.",
                        client.Definition.Name,
                        status.DisabledTill.Value.ToLocalTime());
                    continue;
                }

                yield return client;
            }
        }
    }
}
