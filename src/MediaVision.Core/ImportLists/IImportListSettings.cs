using MediaVision.Core.ThingiProvider;

namespace MediaVision.Core.ImportLists
{
    public interface IImportListSettings : IProviderConfig
    {
        string BaseUrl { get; set; }
    }
}
