using System;

namespace MediaVision.Core.Tv
{
    /// <summary>
    /// IMDb and TVDB episode numbers are not interchangeable identities.
    /// Keep existing monitoring and file associations until a verified,
    /// per-episode provider mapping is available.
    /// </summary>
    public sealed class ImdbEpisodeIdentityConflictException : InvalidOperationException
    {
        public ImdbEpisodeIdentityConflictException(string message)
            : base(message)
        {
        }
    }
}
