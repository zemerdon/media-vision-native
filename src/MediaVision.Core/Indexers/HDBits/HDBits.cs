using System.Collections.Generic;
using System.Threading.Tasks;
using MediaVision.Common.Http;
using MediaVision.Core.Configuration;
using MediaVision.Core.IndexerSearch.Definitions;
using MediaVision.Core.Localization;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Parser;
using MediaVision.Core.Parser.Model;
using NLog;

namespace MediaVision.Core.Indexers.HDBits
{
    public class HDBits : HttpIndexerBase<HDBitsSettings>, IMovieIndexer
    {
        public override string Name => "HDBits";
        public override DownloadProtocol Protocol => DownloadProtocol.Torrent;
        public override bool SupportsRss => true;
        public override bool SupportsSearch => true;
        public override int PageSize => 100;

        public HDBits(IHttpClient httpClient, IIndexerStatusService indexerStatusService, IConfigService configService, IParsingService parsingService, Logger logger, ILocalizationService localizationService, IEventAggregator events)
            : base(httpClient, indexerStatusService, configService, parsingService, logger, localizationService, events)
        {
        }

        public Task<IList<ReleaseInfo>> Fetch(MovieSearchCriteria searchCriteria)
        {
            return FetchMovieReleases(searchCriteria);
        }

        public override IIndexerRequestGenerator GetRequestGenerator()
        {
            return new HDBitsRequestGenerator { Settings = Settings };
        }

        public override IParseIndexerResponse GetParser()
        {
            return new HDBitsParser(Settings);
        }
    }
}
