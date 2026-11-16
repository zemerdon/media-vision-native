using System;

namespace MediaVision.Core.Update
{
    public interface IMediaVisionReleaseChannelMapper
    {
        string GetChannel(string legacyBranchOrChannel);
    }

    public class MediaVisionReleaseChannelMapper : IMediaVisionReleaseChannelMapper
    {
        public string GetChannel(string legacyBranchOrChannel)
        {
            var value = (legacyBranchOrChannel ?? string.Empty)
                .Trim()
                .ToLowerInvariant();

            // Develop is the only active native update channel. Legacy
            // Stable/main config values migrate without changing the user's
            // Series/Movie settings or modifying operational media.
            value = value switch
            {
                "" or "main" or "master" or "v5-main" or "stable"
                    or "develop" or "development" or "v5-develop" => "develop",
                _ => value
            };

            if (!string.Equals(value, "develop", StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"Unsupported Media Vision update channel: {legacyBranchOrChannel}",
                    nameof(legacyBranchOrChannel));
            }

            return value;
        }
    }
}
