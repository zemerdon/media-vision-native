using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Plex
{
    public class PlexVersionException : MediaVisionException
    {
        public PlexVersionException(string message)
            : base(message)
        {
        }

        public PlexVersionException(string message, params object[] args)
            : base(message, args)
        {
        }
    }
}
