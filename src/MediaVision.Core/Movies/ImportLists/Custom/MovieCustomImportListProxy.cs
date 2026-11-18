using System;
using System.Collections.Generic;
using System.Net;
using FluentValidation.Results;
using MediaVision.Common.Extensions;
using MediaVision.Common.Http;
using MediaVision.Core.Localization;
using Newtonsoft.Json;
using NLog;

namespace MediaVision.Core.Movies.ImportLists.Custom
{
    public interface IMovieCustomImportListProxy
    {
        List<MovieCustomImportListResource> GetMovies(
            MovieCustomImportListSettings settings);

        ValidationFailure Test(MovieCustomImportListSettings settings);
    }

    public class MovieCustomImportListProxy : IMovieCustomImportListProxy
    {
        private readonly IHttpClient _httpClient;
        private readonly ILocalizationService _localizationService;
        private readonly Logger _logger;

        public MovieCustomImportListProxy(
            IHttpClient httpClient,
            ILocalizationService localizationService,
            Logger logger)
        {
            _httpClient = httpClient;
            _localizationService = localizationService;
            _logger = logger;
        }

        public List<MovieCustomImportListResource> GetMovies(
            MovieCustomImportListSettings settings)
        {
            if (settings.BaseUrl.IsNullOrWhiteSpace())
            {
                return new List<MovieCustomImportListResource>();
            }

            var baseUrl = settings.BaseUrl.TrimEnd('/');
            var request = new HttpRequestBuilder(baseUrl)
                .Accept(HttpAccept.Json)
                .AllowRedirect()
                .Build();

            var response = _httpClient.Get(request);

            return JsonConvert.DeserializeObject<List<MovieCustomImportListResource>>(
                       response.Content) ??
                   new List<MovieCustomImportListResource>();
        }

        public ValidationFailure Test(MovieCustomImportListSettings settings)
        {
            try
            {
                GetMovies(settings);
            }
            catch (HttpException ex)
            {
                if (ex.Response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    _logger.Error(
                        ex,
                        "There was an authorization issue retrieving the Movie import list.");

                    return new ValidationFailure(
                        nameof(MovieCustomImportListSettings.BaseUrl),
                        _localizationService.GetLocalizedString(
                            "ImportListsCustomListValidationAuthenticationFailure"));
                }

                _logger.Error(ex, "Unable to connect to Movie import list.");

                return new ValidationFailure(
                    nameof(MovieCustomImportListSettings.BaseUrl),
                    _localizationService.GetLocalizedString(
                        "ImportListsCustomListValidationConnectionError",
                        new Dictionary<string, object>
                        {
                            { "exceptionStatusCode", ex.Response.StatusCode }
                        }));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Unable to connect to Movie import list.");

                return new ValidationFailure(
                    string.Empty,
                    _localizationService.GetLocalizedString(
                        "ImportListsValidationUnableToConnectException",
                        new Dictionary<string, object>
                        {
                            { "exceptionMessage", ex.Message }
                        }));
            }

            return null;
        }
    }
}
