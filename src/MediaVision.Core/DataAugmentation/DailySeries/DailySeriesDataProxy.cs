using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Cloud;
using MediaVision.Common.Http;
using NLog;

namespace MediaVision.Core.DataAugmentation.DailySeries
{
    public interface IDailySeriesDataProxy
    {
        IEnumerable<int> GetDailySeriesIds();
    }

    public class DailySeriesDataProxy : IDailySeriesDataProxy
    {
        private readonly IHttpClient _httpClient;
        private readonly IHttpRequestBuilderFactory _requestBuilder;
        private readonly Logger _logger;
        private readonly bool _servicesConfigured;

        public DailySeriesDataProxy(IHttpClient httpClient, IMediaVisionCloudRequestBuilder requestBuilder, Logger logger)
        {
            _httpClient = httpClient;
            _requestBuilder = requestBuilder.Services;
            _servicesConfigured = requestBuilder.ServicesConfigured;
            _logger = logger;
        }

        public IEnumerable<int> GetDailySeriesIds()
        {
            // This first-party endpoint is genuinely optional. When the
            // operator hasn't configured it, do not call the fail-closed
            // loopback placeholder or record an avoidable warning.
            if (!_servicesConfigured)
            {
                return Array.Empty<int>();
            }

            try
            {
                var dailySeriesRequest = _requestBuilder.Create()
                                                        .Resource("/dailyseries")
                                                        .Build();

                var response = _httpClient.Get<List<DailySeries>>(dailySeriesRequest);
                return response.Resource.Select(c => c.TvdbId);
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Optional Daily Series metadata feed unavailable; schedule enrichment skipped and existing Series data preserved");
                return Array.Empty<int>();
            }
        }
    }
}
