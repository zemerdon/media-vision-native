using System.Net;
using System.Threading.Tasks;
using MediaVision.Common.Disk;
using MediaVision.Common.Http;
using MediaVision.Core.Configuration;
using MediaVision.Core.Exceptions;
using MediaVision.Core.Indexers;
using MediaVision.Core.Localization;
using MediaVision.Core.Organizer;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.RemotePathMappings;
using MediaVision.Core.ThingiProvider;
using NLog;

namespace MediaVision.Core.Download
{
    public abstract class UsenetClientBase<TSettings> : DownloadClientBase<TSettings>
        where TSettings : IProviderConfig, new()
    {
        protected readonly IHttpClient _httpClient;
        private readonly IValidateNzbs _nzbValidationService;

        protected UsenetClientBase(IHttpClient httpClient,
                                   IConfigService configService,
                                   IDiskProvider diskProvider,
                                   IRemotePathMappingService remotePathMappingService,
                                   IValidateNzbs nzbValidationService,
                                   Logger logger,
                                   ILocalizationService localizationService)
            : base(configService, diskProvider, remotePathMappingService, logger, localizationService)
        {
            _httpClient = httpClient;
            _nzbValidationService = nzbValidationService;
        }

        public override DownloadProtocol Protocol => DownloadProtocol.Usenet;

        protected abstract string AddFromNzbFile(RemoteEpisode remoteEpisode, string filename, byte[] fileContent);

        public override async Task<string> Download(RemoteEpisode remoteEpisode, IIndexer indexer)
        {
            var nzb = await DownloadNzbRelease(remoteEpisode.Release, indexer, "episode");
            return AddFromNzbFile(remoteEpisode, nzb.Filename, nzb.Data);
        }

        protected async Task<(string Filename, byte[] Data)> DownloadNzbRelease(ReleaseInfo release, IIndexer indexer, string mediaType)
        {
            var url = release.DownloadUrl;
            var filename = FileNameBuilder.CleanFileName(release.Title) + ".nzb";

            byte[] nzbData;

            try
            {
                var request = indexer?.GetDownloadRequest(url) ?? new HttpRequest(url);
                request.RateLimitKey = release.IndexerId.ToString();
                request.AllowAutoRedirect = true;

                var response = await RetryStrategy
                    .ExecuteAsync(static async (state, token) => await state._httpClient.GetAsync(state.request, token), (_httpClient, request))
                    .ConfigureAwait(false);

                nzbData = response.ResponseData;

                _logger.Debug("Downloaded nzb for {0} '{1}' finished ({2} bytes from {3})", mediaType, release.Title, nzbData.Length, url);
            }
            catch (HttpException ex)
            {
                if (ex.Response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
                {
                    _logger.Error(ex, "Downloading nzb file for {0} '{1}' failed since it no longer exists ({2})", mediaType, release.Title, url);
                    throw new ReleaseUnavailableException(release, "Downloading nzb failed", ex);
                }

                if ((int)ex.Response.StatusCode == 429)
                {
                    _logger.Error("API Grab Limit reached for {0}", url);
                }
                else
                {
                    _logger.Error(ex, "Downloading nzb for {0} '{1}' failed ({2})", mediaType, release.Title, url);
                }

                throw new ReleaseDownloadException(release, "Downloading nzb failed", ex);
            }
            catch (WebException ex)
            {
                _logger.Error(ex, "Downloading nzb for {0} '{1}' failed ({2})", mediaType, release.Title, url);
                throw new ReleaseDownloadException(release, "Downloading nzb failed", ex);
            }

            _nzbValidationService.Validate(filename, nzbData);
            _logger.Info("Adding report [{0}] to the queue.", release.Title);

            return (filename, nzbData);
        }
    }
}
