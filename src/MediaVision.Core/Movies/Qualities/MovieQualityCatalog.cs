using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Movies.Qualities
{
    /// <summary>
    /// Movie quality identities are distinct from Series. Movie IDs 20, 21
    /// and 22 have different meanings, and 23-31 are Movie-only identities.
    /// This catalog never changes Series Quality.All or the Series weights.
    /// </summary>
    public static class MovieQualityCatalog
    {
        private static readonly IReadOnlyList<QualityDefinition> Definitions = CreateDefinitions();
        private static readonly Dictionary<int, Quality> ById =
            Definitions.ToDictionary(definition => definition.Quality.Id, definition => definition.Quality);

        public static IReadOnlyList<QualityDefinition> DefaultQualityDefinitions => Definitions;

        public static Quality FindById(int id)
        {
            if (!ById.TryGetValue(id, out var quality))
            {
                throw new ArgumentException("ID does not match a known Movie quality", nameof(id));
            }

            return quality;
        }

        public static bool TryFindById(int id, out Quality quality)
        {
            return ById.TryGetValue(id, out quality);
        }

        // This conversion is ONLY for the output of the shared release-title
        // parser. Do not apply it to persisted Movies quality IDs: their 20,
        // 21 and 22 are already Movie-specific identities.
        public static QualityModel FromSeriesParser(QualityModel model)
        {
            if (model?.Quality == null)
            {
                return model;
            }

            var movieId = model.Quality.Id switch
            {
                13 => 20, // Series Bluray-480p
                22 => 21, // Series Bluray-576p
                20 => 30, // Series Bluray-1080p Remux
                21 => 31, // Series Bluray-2160p Remux
                _ => model.Quality.Id
            };

            model.Quality = FindById(movieId);
            return model;
        }

        public static QualityModel Normalize(QualityModel quality)
        {
            if (quality?.Quality != null)
            {
                quality.Quality = FindById(quality.Quality.Id);
            }

            return quality;
        }

        public static void Normalize(QualityProfileQualityItem item)
        {
            if (item == null)
            {
                return;
            }

            if (item.Quality != null)
            {
                item.Quality = FindById(item.Quality.Id);
            }

            if (item.Items != null)
            {
                foreach (var child in item.Items)
                {
                    Normalize(child);
                }
            }
        }

        private static IReadOnlyList<QualityDefinition> CreateDefinitions()
        {
            var definitions = new List<QualityDefinition>();
            void Add(int id, string name, QualitySource source, int resolution, string group = null)
            {
                var quality = new Quality
                {
                    Id = id, Name = name, Source = source, Resolution = resolution
                };

                definitions.Add(new QualityDefinition(quality)
                {
                    Weight = definitions.Count + 1,
                    Title = name,
                    GroupName = group,

                    // These are Movie-specific defaults, not Series MB/min limits.
                    MinSize = 4,
                    PreferredSize = 5,
                    MaxSize = 30
                });
            }

            Add(0, "Unknown", QualitySource.Unknown, 0);
            Add(24, "WORKPRINT", QualitySource.Unknown, 480);
            Add(25, "CAM", QualitySource.Unknown, 480);
            Add(26, "TELESYNC", QualitySource.Unknown, 480);
            Add(27, "TELECINE", QualitySource.Unknown, 480);
            Add(29, "REGIONAL", QualitySource.Unknown, 480);
            Add(28, "DVDSCR", QualitySource.DVD, 480);
            Add(1, "SDTV", QualitySource.Television, 480);
            Add(2, "DVD", QualitySource.DVD, 480);
            Add(23, "DVD-R", QualitySource.DVD, 480);
            Add(8, "WEBDL-480p", QualitySource.Web, 480, "WEB 480p");
            Add(12, "WEBRip-480p", QualitySource.WebRip, 480, "WEB 480p");
            Add(20, "Bluray-480p", QualitySource.Bluray, 480);
            Add(21, "Bluray-576p", QualitySource.Bluray, 576);
            Add(4, "HDTV-720p", QualitySource.Television, 720);
            Add(5, "WEBDL-720p", QualitySource.Web, 720, "WEB 720p");
            Add(14, "WEBRip-720p", QualitySource.WebRip, 720, "WEB 720p");
            Add(6, "Bluray-720p", QualitySource.Bluray, 720);
            Add(9, "HDTV-1080p", QualitySource.Television, 1080);
            Add(3, "WEBDL-1080p", QualitySource.Web, 1080, "WEB 1080p");
            Add(15, "WEBRip-1080p", QualitySource.WebRip, 1080, "WEB 1080p");
            Add(7, "Bluray-1080p", QualitySource.Bluray, 1080);
            Add(30, "Remux-1080p", QualitySource.BlurayRaw, 1080);
            Add(16, "HDTV-2160p", QualitySource.Television, 2160);
            Add(18, "WEBDL-2160p", QualitySource.Web, 2160, "WEB 2160p");
            Add(17, "WEBRip-2160p", QualitySource.WebRip, 2160, "WEB 2160p");
            Add(19, "Bluray-2160p", QualitySource.Bluray, 2160);
            Add(31, "Remux-2160p", QualitySource.BlurayRaw, 2160);
            Add(22, "BR-DISK", QualitySource.BlurayRaw, 2160);
            Add(10, "Raw-HD", QualitySource.TelevisionRaw, 1080);
            return definitions;
        }
    }
}
