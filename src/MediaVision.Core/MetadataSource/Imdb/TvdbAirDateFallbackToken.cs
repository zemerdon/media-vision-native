using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public static class TvdbAirDateFallbackToken
    {
        // Snapshot fingerprint, not an authentication token. The API still
        // checks user authentication and recomputes candidate evidence on POST.
        public static string ForRow(string imdbSeriesId, int tvdbSeriesId, TvdbAirDateFallbackRow row)
        {
            var parts = string.Join("\n", new[]
            {
                imdbSeriesId ?? "",
                tvdbSeriesId.ToString(CultureInfo.InvariantCulture),
                row.EpisodeId.ToString(CultureInfo.InvariantCulture),
                row.SeasonNumber.ToString(CultureInfo.InvariantCulture),
                row.EpisodeNumber.ToString(CultureInfo.InvariantCulture),
                row.ImdbEpisodeId ?? "",
                row.ImdbTitle ?? "",
                row.TvdbEpisodeId.ToString(CultureInfo.InvariantCulture),
                row.TvdbTitle ?? "",
                row.AirDate ?? "",
                row.AirDateUtc?.ToString("o", CultureInfo.InvariantCulture) ?? ""
            });

            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(parts)));
        }
    }
}
