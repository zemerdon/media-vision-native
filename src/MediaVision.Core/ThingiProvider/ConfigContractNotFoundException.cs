using MediaVision.Common.Exceptions;

namespace MediaVision.Core.ThingiProvider
{
    public class ConfigContractNotFoundException : MediaVisionException
    {
        public ConfigContractNotFoundException(string contract)
            : base("Couldn't find config contract " + contract)
        {
        }
    }
}
