using System;
using System.Collections.Generic;
using System.Text.Json;
using MediaVision.Core.Movies.DownloadClients;
using MediaVision.Core.Movies.Indexers;

namespace MediaVision.Core.Movies
{
    /// <summary>
    /// Reads legacy Movie-owned provider rows that were persisted using a
    /// transport/Series contract name. Does not read Series provider rows.
    /// No persistent migration or cross-manager fallback is required.
    /// </summary>
    public static class MovieProviderLegacySettings
    {
        public static Type ResolveContract(string implementation, string contract, Type existing)
        {
            return (implementation, contract) switch
            {
                ("QBittorrent", "QBittorrentSettings" or "MovieQBittorrentSettings") => typeof(MovieQBittorrentSettings),
                ("Sabnzbd", "SabnzbdSettings" or "MovieSabnzbdSettings") => typeof(MovieSabnzbdSettings),
                ("Torznab", "TorznabSettings" or "MovieTorznabSettings") => typeof(MovieTorznabSettings),
                ("Newznab", "NewznabSettings" or "MovieNewznabSettings") => typeof(MovieNewznabSettings),
                ("HDBits", "HDBitsSettings" or "MovieHDBitsSettings") => typeof(MovieHDBitsSettings),
                ("FileList", "FileListSettings" or "MovieFileListSettings") => typeof(MovieFileListSettings),
                _ => existing
            };
        }

        public static string NormalizeJson(string implementation, string json)
        {
            if (string.IsNullOrWhiteSpace(json) ||
                (implementation != "QBittorrent" && implementation != "Sabnzbd"))
            {
                return json;
            }

            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return json;
            }

            // Legacy Movie clients stored movieCategory etc. under Radarr-style
            // names. New Movie contracts call these Category/RecentPriority.
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["movieCategory"] = "category",
                ["movieImportedCategory"] = "importedCategory",
                ["recentMoviePriority"] = "recentPriority",
                ["olderMoviePriority"] = "olderPriority"
            };

            var settings = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                settings[property.Name] = property.Value.Clone();
            }

            foreach (var (oldName, newName) in names)
            {
                if (settings.TryGetValue(oldName, out var value) &&
                    !settings.ContainsKey(newName))
                {
                    settings[newName] = value;
                }

                settings.Remove(oldName);
            }

            return JsonSerializer.Serialize(settings);
        }
    }
}
