using MediaVision.Core.Download.Clients.NzbVortex.JsonConverters;
using Newtonsoft.Json;

namespace MediaVision.Core.Download.Clients.NzbVortex.Responses
{
    public class NzbVortexResponseBase
    {
        [JsonConverter(typeof(NzbVortexResultTypeConverter))]
        public NzbVortexResultType Result { get; set; }
    }
}
