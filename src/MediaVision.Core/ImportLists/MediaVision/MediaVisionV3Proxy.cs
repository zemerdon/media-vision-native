using System;
using System.Collections.Generic;
using System.Net;
using FluentValidation.Results;
using MediaVision.Common.Extensions;
using MediaVision.Common.Http;
using MediaVision.Core.Localization;
using Newtonsoft.Json;
using NLog;

namespace MediaVision.Core.ImportLists.MediaVision
{
    public interface IMediaVisionV3Proxy
    {
        List<MediaVisionSeries> GetSeries(MediaVisionSettings settings);
        List<MediaVisionProfile> GetQualityProfiles(MediaVisionSettings settings);
        List<MediaVisionProfile> GetLanguageProfiles(MediaVisionSettings settings);
        List<MediaVisionRootFolder> GetRootFolders(MediaVisionSettings settings);
        List<MediaVisionTag> GetTags(MediaVisionSettings settings);
        ValidationFailure Test(MediaVisionSettings settings);
    }

    public class MediaVisionV3Proxy : IMediaVisionV3Proxy
    {
        private readonly IHttpClient _httpClient;
        private readonly Logger _logger;
        private readonly ILocalizationService _localizationService;

        public MediaVisionV3Proxy(IHttpClient httpClient, ILocalizationService localizationService, Logger logger)
        {
            _httpClient = httpClient;
            _localizationService = localizationService;
            _logger = logger;
        }

        public List<MediaVisionSeries> GetSeries(MediaVisionSettings settings)
        {
            return Execute<MediaVisionSeries>("/api/v3/series", settings);
        }

        public List<MediaVisionProfile> GetQualityProfiles(MediaVisionSettings settings)
        {
            return Execute<MediaVisionProfile>("/api/v3/qualityprofile", settings);
        }

        public List<MediaVisionProfile> GetLanguageProfiles(MediaVisionSettings settings)
        {
            return Execute<MediaVisionProfile>("/api/v3/languageprofile", settings);
        }

        public List<MediaVisionRootFolder> GetRootFolders(MediaVisionSettings settings)
        {
            return Execute<MediaVisionRootFolder>("api/v3/rootfolder", settings);
        }

        public List<MediaVisionTag> GetTags(MediaVisionSettings settings)
        {
            return Execute<MediaVisionTag>("/api/v3/tag", settings);
        }

        public ValidationFailure Test(MediaVisionSettings settings)
        {
            try
            {
                GetSeries(settings);
            }
            catch (HttpException ex)
            {
                if (ex.Response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    _logger.Error(ex, "API Key is invalid");
                    return new ValidationFailure("ApiKey", _localizationService.GetLocalizedString("ImportListsValidationInvalidApiKey"));
                }

                if (ex.Response.HasHttpRedirect)
                {
                    _logger.Error(ex, "MediaVision returned redirect and is invalid");
                    return new ValidationFailure("BaseUrl", _localizationService.GetLocalizedString("ImportListsMediaVisionValidationInvalidUrl"));
                }

                _logger.Error(ex, "Unable to connect to import list.");
                return new ValidationFailure(string.Empty, _localizationService.GetLocalizedString("ImportListsValidationUnableToConnectException", new Dictionary<string, object> { { "exceptionMessage", ex.Message } }));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Unable to connect to import list.");
                return new ValidationFailure(string.Empty, _localizationService.GetLocalizedString("ImportListsValidationUnableToConnectException", new Dictionary<string, object> { { "exceptionMessage", ex.Message } }));
            }

            return null;
        }

        private List<TResource> Execute<TResource>(string resource, MediaVisionSettings settings)
        {
            if (settings.BaseUrl.IsNullOrWhiteSpace() || settings.ApiKey.IsNullOrWhiteSpace())
            {
                return new List<TResource>();
            }

            var baseUrl = settings.BaseUrl.TrimEnd('/');

            var request = new HttpRequestBuilder(baseUrl).Resource(resource)
                .Accept(HttpAccept.Json)
                .SetHeader("X-Api-Key", settings.ApiKey)
                .Build();

            var response = _httpClient.Get(request);

            if ((int)response.StatusCode >= 300)
            {
                throw new HttpException(response);
            }

            var results = JsonConvert.DeserializeObject<List<TResource>>(response.Content);

            return results;
        }
    }
}
