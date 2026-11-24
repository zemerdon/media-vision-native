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

            // Single release channel: Stable. Old persisted configuration
            // aliases are accepted ONLY to migrate pre-existing installations;
            // they never enable or advertise another release channel.
            value = value switch
            {
                "" or "main" or "master" or "v5-main" or "stable"
                    or "develop" or "development" or "v5-develop" => "stable",
                _ => value
            };

            if (value != "stable")
            {
                throw new ArgumentException(
                    $"Unsupported Media Vision update channel: {legacyBranchOrChannel}",
                    nameof(legacyBranchOrChannel));
            }

            return value;
        }
    }
}
