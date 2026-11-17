using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public static class ImdbTsvReader
    {
        private static readonly HashSet<string> IndexedTitleTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "tvEpisode",
            "tvMiniSeries",
            "tvSeries"
        };

        public static IEnumerable<ImdbTitleEntry> ReadTitles(Stream gzipped)
        {
            foreach (var fields in ReadRows(gzipped, 9))
            {
                if (!IndexedTitleTypes.Contains(fields[1]))
                {
                    continue;
                }

                var tconst = ParseTconst(fields[0]);

                if (tconst <= 0)
                {
                    continue;
                }

                yield return new ImdbTitleEntry
                {
                    Tconst = tconst,
                    TitleType = fields[1],
                    PrimaryTitle = NullIfMissing(fields[2]),
                    OriginalTitle = NullIfMissing(fields[3]),
                    StartYear = ParseNumber(fields[5]),
                    EndYear = ParseNumber(fields[6]),
                    RuntimeMinutes = ParseNumber(fields[7]),
                    Genres = ParseGenres(fields[8])
                };
            }
        }

        public static IEnumerable<ImdbEpisodeEntry> ReadEpisodes(Stream gzipped)
        {
            foreach (var fields in ReadRows(gzipped, 4))
            {
                var tconst = ParseTconst(fields[0]);
                var parentTconst = ParseTconst(fields[1]);

                if (tconst <= 0 || parentTconst <= 0)
                {
                    continue;
                }

                yield return new ImdbEpisodeEntry
                {
                    Tconst = tconst,
                    ParentTconst = parentTconst,
                    SeasonNumber = ParseNumber(fields[2]),
                    EpisodeNumber = ParseNumber(fields[3])
                };
            }
        }

        public static long ParseTconst(string value)
        {
            if (value == null || value.Length < 3 || !value.StartsWith("tt", StringComparison.Ordinal))
            {
                return 0;
            }

            return long.TryParse(value.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
        }

        public static string FormatTconst(long value)
        {
            return value > 0 ? $"tt{value:D7}" : null;
        }

        private static IEnumerable<string[]> ReadRows(Stream gzipped, int expectedColumns)
        {
            using var decompressed = new GZipStream(gzipped, CompressionMode.Decompress, true);
            using var reader = new StreamReader(decompressed);

            reader.ReadLine();

            while (reader.ReadLine() is { } line)
            {
                var fields = line.Split('\t');

                if (fields.Length >= expectedColumns)
                {
                    yield return fields;
                }
            }
        }

        private static int ParseNumber(string value)
        {
            return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
        }

        private static string NullIfMissing(string value)
        {
            return value == "\\N" ? null : value;
        }

        private static List<string> ParseGenres(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "\\N")
            {
                return new List<string>();
            }

            return value.Split(',')
                        .Where(v => !string.IsNullOrWhiteSpace(v))
                        .ToList();
        }
    }
}
