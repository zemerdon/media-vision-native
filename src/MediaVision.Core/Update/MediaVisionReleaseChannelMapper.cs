using System;
using System.Text.RegularExpressions;

namespace MediaVision.Core.Update
{
    public interface IMediaVisionReleaseChannelMapper
    {
        string GetChannel(string legacyBranchOrChannel);
    }

    public class MediaVisionReleaseChannelMapper : IMediaVisionReleaseChannelMapper
    {
        private static readonly Regex ChannelRegex = new("^[a-z][a-z0-9-]*$", RegexOptions.Compiled);

        public string GetChannel(string legacyBranchOrChannel)
        {
            var value = (legacyBranchOrChannel ?? string.Empty)
                .Trim()
                .ToLowerInvariant();

            value = value switch
            {
                "" => "stable",
                "main" => "stable",
                "master" => "stable",
                "v5-main" => "stable",
                "develop" => "develop",
                "development" => "develop",
                "v5-develop" => "develop",
                _ => value
            };

            if (!ChannelRegex.IsMatch(value))
            {
                throw new ArgumentException(
                    $"Invalid Media Vision update channel: {legacyBranchOrChannel}",
                    nameof(legacyBranchOrChannel));
            }

            return value;
        }
    }
}
