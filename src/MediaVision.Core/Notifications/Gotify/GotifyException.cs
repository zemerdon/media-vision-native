using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.Gotify
{
    public class GotifyException : MediaVisionException
    {
        public GotifyException(string message)
            : base(message)
        {
        }

        public GotifyException(string message, params object[] args)
            : base(message, args)
        {
        }

        public GotifyException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
