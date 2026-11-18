using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Plex
{
    public class PlexException : MediaVisionException
    {
        public PlexException(string message)
            : base(message)
        {
        }

        public PlexException(string message, params object[] args)
            : base(message, args)
        {
        }

        public PlexException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
