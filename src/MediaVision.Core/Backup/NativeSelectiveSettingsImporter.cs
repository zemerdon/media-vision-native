using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Linq;
using System.Text.Json;
using Dapper;

namespace MediaVision.Core.Backup
{
    /// <summary>
    /// The selective database import never touches media, root folders,
    /// profiles assigned to titles, providers or the opposite manager.
    /// New records get new destination IDs; existing same-name records stay.
    /// </summary>
    public static class NativeSelectiveSettingsImporter
    {
        private sealed class ExternalFilter
        {
            public string Label { get; set; }
            public string Filters { get; set; }
        }

        private sealed class ExternalDelayProfile
        {
            public bool EnableUsenet { get; set; }
            public bool EnableTorrent { get; set; }
            public int PreferredProtocol { get; set; }
            public int UsenetDelay { get; set; }
            public int TorrentDelay { get; set; }
            public bool BypassIfHighestQuality { get; set; }
            public bool BypassIfAboveCustomFormatScore { get; set; }
            public int MinimumCustomFormatScore { get; set; }
            public string Tags { get; set; }
        }

        private sealed class ExternalReleaseProfile
        {
            public string Name { get; set; }
            public bool Enabled { get; set; }
            public string Required { get; set; }
            public string Ignored { get; set; }
            public bool AirDateRestriction { get; set; }
            public int AirDateGracePeriod { get; set; }
            public bool AllowSeasonPackWithoutAllEpisodesAired { get; set; }
        }

        public static NativeBackupImportResult Import(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            NativeBackupImportPreview preview,
            NativeBackupImportOptions options)
        {
            if (!options.IsSelectiveImport || options.OverwriteTarget)
            {
                throw new InvalidOperationException(
                    "Selective import requires a non-destructive section selection.");
            }

            var imported = 0;
            if (options.SelectOverviewFilters)
            {
                imported += ImportOverviewFilters(
                    source, destination, transaction, preview);
            }

            if (options.SelectReleaseProfiles)
            {
                imported += ImportReleaseProfiles(
                    source, destination, transaction, preview);
            }

            if (options.SelectTagDefinitions)
            {
                imported += ImportTagDefinitions(
                    source, destination, transaction, preview);
            }

            if (options.SelectDelayProfiles)
            {
                imported += ImportDelayProfiles(
                    source, destination, transaction, preview);
            }

            return new NativeBackupImportResult
            {
                Source = preview.Source,
                Target = preview.Target,
                RestartRequired = options.SelectDelayProfiles || options.SelectTagDefinitions,
                ImportedItems = imported,
                SkippedItems = preview.SkippedItems,
                Warnings = preview.Warnings.ToList()
            };
        }

        private static bool IsValidJsonArray(string json, JsonValueKind itemType)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > 65536)
            {
                return false;
            }

            try
            {
                using var document = JsonDocument.Parse(json);
                return document.RootElement.ValueKind == JsonValueKind.Array &&
                       document.RootElement.EnumerateArray().All(
                           item => item.ValueKind == itemType);
            }
            catch (JsonException)
            {
                return false;
            }
        }

        private static int ImportOverviewFilters(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            NativeBackupImportPreview preview)
        {
            var type = preview.Target == NativeBackupTargetManager.Series
                ? "series" : "movie";
            var existing = new HashSet<string>(
                destination.Query<string>(
                    @"SELECT ""Label"" FROM ""CustomFilters"" WHERE lower(""Type"") = @Type",
                    new { Type = type },
                    transaction)
                    .Where(label => !string.IsNullOrWhiteSpace(label)),
                StringComparer.OrdinalIgnoreCase);

            var imported = 0;
            foreach (var filter in source.Query<ExternalFilter>(
                @"SELECT ""Label"", ""Filters"" FROM ""CustomFilters""
                  WHERE lower(""Type"") = @Type",
                new { Type = type }))
            {
                var label = filter.Label?.Trim();
                if (string.IsNullOrWhiteSpace(label) || label.Length > 200 ||
                    !IsValidJsonArray(filter.Filters, JsonValueKind.Object))
                {
                    preview.SkippedItems++;
                    preview.Warnings.Add(
                        "Skipped an invalid overview filter name or filter definition.");
                    continue;
                }

                if (!existing.Add(label))
                {
                    preview.SkippedItems++;
                    continue;
                }

                destination.Execute(
                    @"INSERT INTO ""CustomFilters"" (""Type"", ""Label"", ""Filters"")
                      VALUES (@Type, @Label, @Filters)",
                    new { Type = type, Label = label, filter.Filters },
                    transaction);
                imported++;
            }

            return imported;
        }

        private static int ImportTagDefinitions(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            NativeBackupImportPreview preview)
        {
            var target = preview.Target == NativeBackupTargetManager.Series
                ? "Tags" : "MovieTags";
            var known = destination.Query<string>(
                $"SELECT \"Label\" FROM \"{target}\"",
                transaction: transaction)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var imported = 0;
            foreach (var name in source.Query<string>(
                @"SELECT ""Label"" FROM ""Tags"""))
            {
                var label = name?.Trim();
                if (string.IsNullOrWhiteSpace(label) || label.Length > 200)
                {
                    preview.SkippedItems++;
                    continue;
                }

                if (!known.Add(label))
                {
                    preview.SkippedItems++;
                    continue;
                }

                destination.Execute(
                    $"INSERT INTO \"{target}\" (\"Label\") VALUES (@Label)",
                    new { Label = label },
                    transaction);
                imported++;
            }

            return imported;
        }

        private static int ImportDelayProfiles(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            NativeBackupImportPreview preview)
        {
            var target = preview.Target == NativeBackupTargetManager.Series
                ? "DelayProfiles" : "MovieDelayProfiles";

            var required = new[]
            {
                "EnableUsenet", "EnableTorrent", "PreferredProtocol",
                "UsenetDelay", "TorrentDelay", "Tags",
                "BypassIfHighestQuality",
                "BypassIfAboveCustomFormatScore", "MinimumCustomFormatScore"
            };
            var sourceColumns = source.Query<string>(
                @"SELECT ""name"" FROM pragma_table_info('DelayProfiles')")
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var targetColumns = destination.Query<string>(
                $"SELECT \"name\" FROM pragma_table_info('{target}')",
                transaction: transaction)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (required.Any(column =>
                !sourceColumns.Contains(column) || !targetColumns.Contains(column)))
            {
                throw new InvalidOperationException(
                    "Delay profile schemas are not compatible; no delay profiles were imported.");
            }

            var sourceRows = source.Query<ExternalDelayProfile>(
                @"SELECT ""EnableUsenet"", ""EnableTorrent"", ""PreferredProtocol"",
                    ""UsenetDelay"", ""TorrentDelay"", ""Tags"",
                    ""BypassIfHighestQuality"", ""BypassIfAboveCustomFormatScore"",
                    ""MinimumCustomFormatScore"" FROM ""DelayProfiles""
                  ORDER BY ""Order"" ASC").ToList();
            var existing = destination.Query<ExternalDelayProfile>(
                $@"SELECT ""EnableUsenet"", ""EnableTorrent"", ""PreferredProtocol"",
                    ""UsenetDelay"", ""TorrentDelay"", ""Tags"",
                    ""BypassIfHighestQuality"", ""BypassIfAboveCustomFormatScore"",
                    ""MinimumCustomFormatScore"" FROM ""{target}""",
                transaction: transaction).ToList();

            bool Equivalent(ExternalDelayProfile left, ExternalDelayProfile right)
            {
                return left.EnableUsenet == right.EnableUsenet &&
                       left.EnableTorrent == right.EnableTorrent &&
                       left.PreferredProtocol == right.PreferredProtocol &&
                       left.UsenetDelay == right.UsenetDelay &&
                       left.TorrentDelay == right.TorrentDelay &&
                       left.BypassIfHighestQuality == right.BypassIfHighestQuality &&
                       left.BypassIfAboveCustomFormatScore == right.BypassIfAboveCustomFormatScore &&
                       left.MinimumCustomFormatScore == right.MinimumCustomFormatScore;
            }

            // The built-in catchall delay often has Order=int.MaxValue.
            // Counting existing rules gives a bounded review position without
            // overflowing that sentinel. Imported rules are quarantined.
            var nextOrder = destination.ExecuteScalar<int>(
                $"SELECT COUNT(*) + 1 FROM \"{target}\"",
                transaction: transaction);
            var imported = 0;
            int? quarantineTag = null;
            var quarantineTable = preview.Target == NativeBackupTargetManager.Series
                ? "Tags" : "MovieTags";

            foreach (var profile in sourceRows)
            {
                // Source tags are manager-owned foreign IDs. Clearing them
                // can change scope, so a tagged source delay is NOT copied.
                if (!string.Equals(profile.Tags?.Trim(), "[]", StringComparison.Ordinal) ||
                    (!profile.EnableUsenet && !profile.EnableTorrent) ||
                    profile.UsenetDelay < 0 || profile.TorrentDelay < 0 ||
                    profile.UsenetDelay > 43200 || profile.TorrentDelay > 43200 ||
                    profile.BypassIfAboveCustomFormatScore ||
                    profile.PreferredProtocol is < 1 or > 2)
                {
                    preview.SkippedItems++;
                    preview.Warnings.Add(
                        "Skipped a tagged, unsupported or unsafe delay policy; " +
                        "review it in the source manager manually.");
                    continue;
                }

                if (existing.Any(item => Equivalent(item, profile)))
                {
                    preview.SkippedItems++;
                    continue;
                }

                // An untagged delay profile would apply immediately to
                // ALL media in the target manager. Make the imported policy
                // dormant with a NEW tag that no existing title possesses.
                // The user must explicitly apply this tag to activate it.
                if (quarantineTag == null)
                {
                    var label = "Imported delay rules - review " +
                        Guid.NewGuid().ToString("N")[..10];
                    destination.Execute(
                        $"INSERT INTO \"{quarantineTable}\" (\"Label\") VALUES (@Label)",
                        new { Label = label },
                        transaction);
                    quarantineTag = destination.ExecuteScalar<int>(
                        "SELECT last_insert_rowid()",
                        transaction: transaction);
                    preview.Warnings.Add(
                        "Imported delay policies are tagged for review and do NOT " +
                        "affect any existing title until you intentionally assign the " +
                        "new review tag to media.");
                }

                destination.Execute(
                    $@"INSERT INTO ""{target}""
                        (""EnableUsenet"", ""EnableTorrent"", ""PreferredProtocol"",
                         ""UsenetDelay"", ""TorrentDelay"", ""Order"", ""Tags"",
                         ""BypassIfHighestQuality"", ""BypassIfAboveCustomFormatScore"",
                         ""MinimumCustomFormatScore"")
                       VALUES (@EnableUsenet, @EnableTorrent, @PreferredProtocol,
                         @UsenetDelay, @TorrentDelay, @Order, @Tags,
                         @BypassIfHighestQuality, @BypassIfAboveCustomFormatScore,
                         @MinimumCustomFormatScore)",
                    new
                    {
                        profile.EnableUsenet,
                        profile.EnableTorrent,
                        profile.PreferredProtocol,
                        profile.UsenetDelay,
                        profile.TorrentDelay,
                        Order = nextOrder++,
                        Tags = "[" + quarantineTag + "]",
                        profile.BypassIfHighestQuality,
                        profile.BypassIfAboveCustomFormatScore,
                        profile.MinimumCustomFormatScore
                    },
                    transaction);
                imported++;
                existing.Add(profile);
            }

            return imported;
        }

        private static int ImportReleaseProfiles(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            NativeBackupImportPreview preview)
        {
            var table = preview.Target == NativeBackupTargetManager.Series
                ? "ReleaseProfiles" : "MovieReleaseProfiles";
            var columns = source.Query<string>(
                @"SELECT ""name"" FROM pragma_table_info('ReleaseProfiles')")
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            string ColumnOrDefault(string name, string fallback)
            {
                return columns.Contains(name) ? ((char)34).ToString() + name + (char)34 : fallback;
            }

            var profilesSql = $@"SELECT
                {ColumnOrDefault("Name", "NULL")} AS ""Name"",
                {ColumnOrDefault("Enabled", "1")} AS ""Enabled"",
                {ColumnOrDefault("Required", "'[]'")} AS ""Required"",
                {ColumnOrDefault("Ignored", "'[]'")} AS ""Ignored"",
                {ColumnOrDefault("AirDateRestriction", "0")} AS ""AirDateRestriction"",
                {ColumnOrDefault("AirDateGracePeriod", "0")} AS ""AirDateGracePeriod"",
                {ColumnOrDefault("AllowSeasonPackWithoutAllEpisodesAired", "0")}
                    AS ""AllowSeasonPackWithoutAllEpisodesAired""
              FROM ""ReleaseProfiles""";

            var existing = new HashSet<string>(
                destination.Query<string>(
                    table == "ReleaseProfiles"
                        ? @"SELECT ""Name"" FROM ""ReleaseProfiles"""
                        : @"SELECT ""Name"" FROM ""MovieReleaseProfiles""",
                    transaction: transaction)
                    .Where(name => !string.IsNullOrWhiteSpace(name)),
                StringComparer.OrdinalIgnoreCase);

            var imported = 0;
            foreach (var profile in source.Query<ExternalReleaseProfile>(profilesSql))
            {
                var name = profile.Name?.Trim();
                if (string.IsNullOrWhiteSpace(name) || name.Length > 200 ||
                    !IsValidJsonArray(profile.Required, JsonValueKind.String) ||
                    !IsValidJsonArray(profile.Ignored, JsonValueKind.String))
                {
                    preview.SkippedItems++;
                    preview.Warnings.Add(
                        "Skipped a release profile with invalid name or word lists.");
                    continue;
                }

                if (!existing.Add(name))
                {
                    preview.SkippedItems++;
                    continue;
                }

                if (preview.Target == NativeBackupTargetManager.Series)
                {
                    destination.Execute(
                        @"INSERT INTO ""ReleaseProfiles""
                            (""Name"", ""Enabled"", ""Required"", ""Ignored"",
                             ""IndexerIds"", ""Tags"", ""ExcludedTags"",
                             ""AirDateRestriction"", ""AirDateGracePeriod"",
                             ""AllowSeasonPackWithoutAllEpisodesAired"")
                          VALUES (@Name, @Enabled, @Required, @Ignored,
                                  '[]', '[]', '[]',
                                  @AirDateRestriction, @AirDateGracePeriod,
                                  @AllowSeasonPackWithoutAllEpisodesAired)",
                        new
                        {
                            Name = name,
                            Enabled = false,
                            profile.Required,
                            profile.Ignored,
                            profile.AirDateRestriction,
                            profile.AirDateGracePeriod,
                            profile.AllowSeasonPackWithoutAllEpisodesAired
                        },
                        transaction);
                }
                else
                {
                    destination.Execute(
                        @"INSERT INTO ""MovieReleaseProfiles""
                            (""Name"", ""Enabled"", ""Required"", ""Ignored"",
                             ""IndexerId"", ""Tags"")
                          VALUES (@Name, @Enabled, @Required, @Ignored, 0, '[]')",
                        new
                        {
                            Name = name,
                            Enabled = false,
                            profile.Required,
                            profile.Ignored
                        },
                        transaction);
                }

                imported++;
            }

            return imported;
        }
    }
}
