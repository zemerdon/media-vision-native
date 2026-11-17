using MediaVision.Common.Exceptions;

namespace MediaVision.Mono.Disk
{
    public class LinuxPermissionsException : MediaVisionException
    {
        public LinuxPermissionsException(string message, params object[] args)
            : base(message, args)
        {
        }

        public LinuxPermissionsException(string message)
            : base(message)
        {
        }
    }
}
