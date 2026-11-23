using System;
using MediaVision.Common.Exceptions;

namespace MediaVision.Core.Notifications.PushBullet
{
    public class PushBulletException : MediaVisionException
    {
        public PushBulletException(string message)
            : base(message)
        {
        }

        public PushBulletException(string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
        }
    }
}
