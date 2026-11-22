using MediaVision.Core.Configuration;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Config
{
    public class UiConfigResource : RestResource
    {
        // Dates
        public string ShortDateFormat { get; set; }
        public string LongDateFormat { get; set; }
        public string TimeFormat { get; set; }
        public string TimeZone { get; set; }
        public bool ShowRelativeDates { get; set; }

        public bool EnableColorImpairedMode { get; set; }
        public string Theme { get; set; }
        public int UILanguage { get; set; }
    }

    public static class UiConfigResourceMapper
    {
        public static UiConfigResource ToResource(IConfigFileProvider config, IConfigService model)
        {
            return new UiConfigResource
            {
                ShortDateFormat = model.ShortDateFormat,
                LongDateFormat = model.LongDateFormat,
                TimeFormat = model.TimeFormat,
                TimeZone = model.TimeZone,
                ShowRelativeDates = model.ShowRelativeDates,

                EnableColorImpairedMode = model.EnableColorImpairedMode,
                Theme = config.Theme,
                UILanguage = model.UILanguage
            };
        }
    }
}
