using MediaVision.Common.Http;
using MediaVision.Core.Configuration;
using MediaVision.Core.Localization;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.Parser;
using NLog;

namespace MediaVision.Core.Indexers.Fanzub
{
    public class Fanzub : HttpIndexerBase<FanzubSettings>
    {
        public override string Name => "Fanzub";

        public override DownloadProtocol Protocol => DownloadProtocol.Usenet;

        public Fanzub(IHttpClient httpClient, IIndexerStatusService indexerStatusService, IConfigService configService, IParsingService parsingService, Logger logger, ILocalizationService localizationService, IEventAggregator events)
            : base(httpClient, indexerStatusService, configService, parsingService, logger, localizationService, events)
        {
        }

        public override IIndexerRequestGenerator GetRequestGenerator()
        {
            return new FanzubRequestGenerator() { Settings = Settings };
        }

        public override IParseIndexerResponse GetParser()
        {
            return new RssParser() { UseEnclosureUrl = true, UseEnclosureLength = true };
        }
    }
}
