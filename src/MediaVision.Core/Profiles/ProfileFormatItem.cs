using MediaVision.Core.CustomFormats;
using MediaVision.Core.Datastore;

namespace MediaVision.Core.Profiles
{
    public class ProfileFormatItem : IEmbeddedDocument
    {
        public CustomFormat Format { get; set; }
        public int Score { get; set; }
    }
}
