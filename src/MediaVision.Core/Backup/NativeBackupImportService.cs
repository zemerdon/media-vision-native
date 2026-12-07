using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using Dapper;
using MediaVision.Common;
using MediaVision.Common.Disk;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using MediaVision.Common.Instrumentation.Extensions;
using MediaVision.Core.Datastore;
using MediaVision.Core.MetadataSource;
using NLog;

namespace MediaVision.Core.Backup
{
    public interface INativeBackupImportService
    {
        NativeBackupImportPreview Preview(string backupPath);
        NativeBackupImportPreview Preview(
            string backupPath,
            IReadOnlyList<NativeBackupRootPathMapping> rootPathMappings);
        NativeBackupImportPreview Preview(
            string backupPath,
            IReadOnlyList<NativeBackupRootPathMapping> rootPathMappings,
            NativeBackupImportOptions options);
        NativeBackupImportResult Import(string backupPath);
        NativeBackupImportResult Import(
            string backupPath,
            IReadOnlyList<NativeBackupRootPathMapping> rootPathMappings);
        NativeBackupImportResult Import(
            string backupPath,
            IReadOnlyList<NativeBackupRootPathMapping> rootPathMappings,
            NativeBackupImportOptions options);
    }

    public class NativeBackupImportService : INativeBackupImportService
    {
        private static readonly HashSet<string> SeriesConfigKeys =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "AutoUnmonitorPreviouslyDownloadedEpisodes",
                "Retention",
                "RecycleBin",
                "RecycleBinCleanupDays",
                "RssSyncInterval",
                "AutoRssGapRecovery",
                "RssGapRecoveryMaxSearches",
                "RssGapRecoveryCooldownMinutes",
                "RssGapRecoveryAutoGrab",
                "MaximumSize",
                "MinimumAge",
                "DownloadPropersAndRepacks",
                "EnableCompletedDownloadHandling",
                "AutoRedownloadFailed",
                "AutoRedownloadFailedFromInteractiveSearch",
                "CreateEmptySeriesFolders",
                "DeleteEmptyFolders",
                "FileDate",
                "DownloadClientWorkingFolders",
                "DownloadClientHistoryLimit",
                "SkipFreeSpaceCheckWhenGrabbing",
                "SkipFreeSpaceCheckWhenImporting",
                "MinimumFreeSpaceWhenImporting",
                "CopyUsingHardlinks",
                "EnableMediaInfo",
                "UseScriptImport",
                "ScriptImportPath",
                "ImportExtraFiles",
                "ExtraFileExtensions",
                "RescanAfterRefresh",
                "EpisodeTitleRequired",
                "UserRejectedExtensions",
                "SeasonPackUpgrade",
                "SeasonPackUpgradeThreshold",
                "SetPermissionsLinux",
                "ChmodFolder",
                "ChownGroup",
                "ListSyncLevel",
                "ListSyncTag"
            };

        private static readonly List<TableCopySpec> SeriesTableCopies =
            new()
            {
                new("QualityDefinitions", "QualityDefinitions"),
                new("CustomFormats", "CustomFormats"),
                new("QualityProfiles", "QualityProfiles", true),
                new("QualityProfileQualityRanks", "QualityProfileQualityRanks"),
                new("NamingConfig", "NamingConfig"),
                new("Tags", "Tags"),
                new("RootFolders", "RootFolders", true),
                new("DownloadClients", "DownloadClients"),
                new("RemotePathMappings", "RemotePathMappings"),
                new("Indexers", "Indexers"),
                new("ImportLists", "ImportLists"),
                new("Notifications", "Notifications"),
                new("Metadata", "Metadata"),
                new("ReleaseProfiles", "ReleaseProfiles"),
                new("DelayProfiles", "DelayProfiles"),
                new("ImportListExclusions", "ImportListExclusions"),
                new("AutoTagging", "AutoTagging")
            };

        private static readonly List<TableCopySpec> MovieTableCopies =
            new()
            {
                new("QualityDefinitions", "MovieQualityDefinitions"),
                new("CustomFormats", "MovieCustomFormats"),
                new("QualityProfiles", "MovieQualityProfiles", true),
                new("DelayProfiles", "MovieDelayProfiles"),
                new("NamingConfig", "MovieNamingConfig"),
                new("Tags", "MovieTags"),
                new("RootFolders", "MovieRootFolders", true),
                new("DownloadClients", "MovieDownloadClients"),
                new("RemotePathMappings", "MovieRemotePathMappings"),
                new("Indexers", "MovieIndexers"),
                new("Notifications", "MovieNotifications"),
                new("Metadata", "MovieMetadata")
            };

        private static readonly string[] SeriesReplacementTables =
        {
            "Series", "Episodes", "EpisodeFiles", "RootFolders", "QualityProfiles",
            "QualityProfileQualityRanks", "QualityDefinitions", "CustomFormats",
            "History", "Blocklist", "PendingReleases", "ExtraFiles", "AlternateTitles"
        };

        private static readonly string[] MovieReplacementTables =
        {
            "Movies", "MovieFiles", "MovieRootFolders", "MovieQualityProfiles",
            "MovieQualityDefinitions", "MovieCustomFormats", "MovieBlocklist",
            "MoviePendingReleases", "MovieExtraFiles", "MovieCredits",
            "MovieAlternateTitles", "MovieCollections", "MovieCollectionMembers"
        };

        private readonly IMainDatabase _mainDatabase;
        private readonly IBackupService _backupService;
        private readonly IArchiveService _archiveService;
        private readonly IAppFolderInfo _appFolderInfo;
        private readonly IDiskProvider _diskProvider;
        private readonly Logger _logger;

        public NativeBackupImportService(
            IMainDatabase mainDatabase,
            IBackupService backupService,
            IArchiveService archiveService,
            IAppFolderInfo appFolderInfo,
            IDiskProvider diskProvider,
            Logger logger)
        {
            _mainDatabase = mainDatabase;
            _backupService = backupService;
            _archiveService = archiveService;
            _appFolderInfo = appFolderInfo;
            _diskProvider = diskProvider;
            _logger = logger;
        }

        public NativeBackupImportPreview Preview(string backupPath)
        {
            return Preview(backupPath, Array.Empty<NativeBackupRootPathMapping>());
        }

        public NativeBackupImportPreview Preview(
            string backupPath,
            IReadOnlyList<NativeBackupRootPathMapping> rootPathMappings)
        {
            return Preview(backupPath, rootPathMappings, new NativeBackupImportOptions
            {
                IncludeProviders = true,
                IncludeConfiguration = true
            });
        }

        public NativeBackupImportPreview Preview(
            string backupPath,
            IReadOnlyList<NativeBackupRootPathMapping> rootPathMappings,
            NativeBackupImportOptions options)
        {
            using var package = OpenPackage(backupPath);
            using var source = OpenSourceDatabase(package.DatabasePath);

            return BuildPreview(source, package, rootPathMappings, options);
        }

        public NativeBackupImportResult Import(string backupPath)
        {
            return Import(backupPath, Array.Empty<NativeBackupRootPathMapping>());
        }

        public NativeBackupImportResult Import(
            string backupPath,
            IReadOnlyList<NativeBackupRootPathMapping> rootPathMappings)
        {
            return Import(backupPath, rootPathMappings, new NativeBackupImportOptions
            {
                IncludeProviders = true,
                IncludeConfiguration = true
            });
        }

        public NativeBackupImportResult Import(
            string backupPath,
            IReadOnlyList<NativeBackupRootPathMapping> rootPathMappings,
            NativeBackupImportOptions options)
        {
            lock (BackupOperationGate.Sync)
            {
            NativeImportProgressContext.Report("Opening source archive", 12);
            using var package = OpenPackage(backupPath);
            using var source = OpenSourceDatabase(package.DatabasePath);

            NativeImportProgressContext.Report("Validating source identities and destination", 18);
            var preview = BuildPreview(source, package, rootPathMappings, options);
            if (!preview.CanImport)
            {
                throw new NativeBackupImportException(
                    HttpStatusCode.Conflict,
                    string.Join(" ", preview.BlockingReasons));
            }

            _logger.ProgressInfo(
                "Creating Media Vision backup before importing native {0} backup",
                preview.Source);

            NativeImportProgressContext.Report("Creating managed restore checkpoint", 28);
            _backupService.Backup(BackupType.Manual);
            NativeImportProgressContext.Report("Opening migration transaction", 38);

            using var destination = _mainDatabase.OpenConnection();
            using var transaction = destination.BeginTransaction();

            try
            {
                // Recheck under the destination transaction. A title or provider may
                // have been added between preview, backup and the first import write.
                var targetChanges = options.IsSelectiveImport
                    ? new List<string>()
                    : GetTargetBlockingReasons(destination, preview.Target, options);
                if (targetChanges.Any())
                {
                    throw new NativeBackupImportException(
                        HttpStatusCode.Conflict,
                        "The target manager changed during import preparation: " +
                        string.Join(" ", targetChanges));
                }

                if (options.OverwriteTarget && !options.IsSelectiveImport)
                {
                    ClearReplacedManager(destination, transaction, preview.Target, options);
                }

                NativeImportProgressContext.Report("Migrating manager-owned records", 48);
                var result = options.IsSelectiveImport
                    ? ImportSelectedSettings(
                        source, destination, transaction, preview, options)
                    : preview.Source switch
                {
                    NativeBackupSourceType.Sonarr =>
                        ImportSeries(source, destination, transaction, preview, preview.RootFolders, options),
                    NativeBackupSourceType.Radarr =>
                        ImportMovies(source, destination, transaction, preview, preview.RootFolders, options),
                    _ => throw new NativeBackupImportException(
                        HttpStatusCode.BadRequest,
                        "Unsupported native backup source.")
                };

                NativeImportProgressContext.Report("Committing migrated records", 96);
                transaction.Commit();
                return result;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
            }
        }

        private NativeBackupImportPreview BuildPreview(
            SQLiteConnection source,
            NativeBackupPackage package,
            IReadOnlyList<NativeBackupRootPathMapping> rootPathMappings,
            NativeBackupImportOptions options)
        {
            var preview = new NativeBackupImportPreview
            {
                OverwriteTarget = options.OverwriteTarget,
                SourceDatabaseHealthy =
                    string.Equals(
                        source.ExecuteScalar<string>("PRAGMA quick_check"),
                        "ok",
                        StringComparison.OrdinalIgnoreCase),
                Source = DetectSource(source),
                SourceVersion = package.SourceVersion,
                SourceMigrationVersion = GetMigrationVersion(source)
            };

            if (!preview.SourceDatabaseHealthy)
            {
                preview.BlockingReasons.Add(
                    "The uploaded backup database failed SQLite quick_check.");
            }

            preview.Target = preview.Source switch
            {
                NativeBackupSourceType.Sonarr =>
                    NativeBackupTargetManager.Series,
                NativeBackupSourceType.Radarr =>
                    NativeBackupTargetManager.Movies,
                _ => NativeBackupTargetManager.None
            };

            switch (preview.Source)
            {
                case NativeBackupSourceType.MediaVision:
                    preview.BlockingReasons.Add(
                        "This is a Media Vision backup. Use Restore Backup instead of Native Backup Import.");
                    break;

                case NativeBackupSourceType.Unknown:
                    preview.BlockingReasons.Add(
                        "The uploaded database is not recognized as a Sonarr or Radarr backup.");
                    break;

                case NativeBackupSourceType.Sonarr:
                    BuildSeriesSections(source, preview);
                    if (!options.IsSelectiveImport)
                    {
                        BuildIdentityReview(source, preview);
                    }

                    break;

                case NativeBackupSourceType.Radarr:
                    BuildMovieSections(source, preview);
                    if (!options.IsSelectiveImport)
                    {
                        BuildIdentityReview(source, preview);
                    }

                    break;
            }

            if (_mainDatabase.DatabaseType != DatabaseType.SQLite)
            {
                preview.BlockingReasons.Add(
                    "Native backup import currently requires a SQLite Media Vision database.");
            }

            if (!options.IsSelectiveImport &&
                preview.Target != NativeBackupTargetManager.None)
            {
                preview.RootFolders = BuildRootFolderMappings(
                    source,
                    rootPathMappings,
                    preview);

                using var destination = _mainDatabase.OpenConnection();
                if (options.OverwriteTarget)
                {
                    var affectedTables = preview.Target == NativeBackupTargetManager.Series
                        ? SeriesReplacementTables
                        : MovieReplacementTables;
                    preview.ExistingTargetRecords = affectedTables
                        .Where(table => TableExists(destination, table))
                        .Sum(table => TableCount(destination, table));

                    preview.Warnings.Add(
                        $"DESTRUCTIVE REPLACEMENT: existing {preview.Target} library, roots, " +
                        $"profiles and associated history will be deleted from Media Vision " +
                        $"and replaced with {preview.Source} snapshot data. " +
                        $"There are {preview.ExistingTargetRecords} existing target rows " +
                        "in the managed replacement tables. The opposite manager is preserved.");
                    preview.Warnings.Add(
                        "This operation does not merge, deduplicate or preserve old title IDs. " +
                        "Do not run while target downloads, imports, RSS or refresh jobs are active.");
                }

                preview.BlockingReasons.AddRange(
                    GetTargetBlockingReasons(
                        destination,
                        preview.Target,
                        options));
                preview.BlockingReasons.AddRange(
                    GetSchemaBlockingReasons(
                        source,
                        destination,
                        preview.Target));
            }

            if (options.IsSelectiveImport)
            {
                if (options.OverwriteTarget)
                {
                    preview.BlockingReasons.Add(
                        "Selected settings import cannot replace a manager library.");
                }

                foreach (var section in preview.Sections)
                {
                    if (section.Name == "Overview Filters" &&
                        TableExists(source, "CustomFilters") &&
                        GetColumns(source, "CustomFilters").Any(column =>
                            column.Name.Equals("Type", StringComparison.OrdinalIgnoreCase)))
                    {
                        section.SourceCount = source.ExecuteScalar<int>(
                            @"SELECT COUNT(*) FROM ""CustomFilters"" WHERE lower(""Type"") = @Type",
                            new
                            {
                                Type = preview.Target == NativeBackupTargetManager.Series
                                    ? "series" : "movie"
                            });
                    }

                    var selected = (section.Name == "Overview Filters" &&
                                    options.SelectOverviewFilters) ||
                                   (section.Name == "Release Profiles" &&
                                    options.SelectReleaseProfiles) ||
                                   (section.Name == "Tags" &&
                                    options.SelectTagDefinitions) ||
                                   (section.Name == "Delay Profiles" &&
                                    options.SelectDelayProfiles);
                    section.Supported = selected;
                    if (!selected)
                    {
                        section.Note = "Not selected; existing settings are preserved.";
                    }
                    else if (section.SourceCount == 0)
                    {
                        section.Note = "No matching records found in this backup.";
                    }
                }

                using var destination = _mainDatabase.OpenConnection();
                foreach (var table in new[]
                {
                    (Selected: options.SelectOverviewFilters,
                     Name: "CustomFilters",
                     Target: "CustomFilters"),
                    (Selected: options.SelectReleaseProfiles,
                     Name: "ReleaseProfiles",
                     Target: preview.Target == NativeBackupTargetManager.Series
                         ? "ReleaseProfiles" : "MovieReleaseProfiles"),
                    (Selected: options.SelectTagDefinitions,
                     Name: "Tags",
                     Target: preview.Target == NativeBackupTargetManager.Series
                         ? "Tags" : "MovieTags"),
                    (Selected: options.SelectDelayProfiles,
                     Name: "DelayProfiles",
                     Target: preview.Target == NativeBackupTargetManager.Series
                         ? "DelayProfiles" : "MovieDelayProfiles")
                })
                {
                    if (table.Selected &&
                        (!TableExists(source, table.Name) ||
                         !TableExists(destination, table.Target)))
                    {
                        preview.BlockingReasons.Add(
                            $"Selected section {table.Name} is not available in this source or target database.");
                    }
                }

                if (options.SelectTagDefinitions &&
                    (!GetColumns(source, "Tags").Any(column =>
                            column.Name.Equals("Label", StringComparison.OrdinalIgnoreCase)) ||
                     !GetColumns(destination,
                            preview.Target == NativeBackupTargetManager.Series
                                ? "Tags" : "MovieTags").Any(column =>
                            column.Name.Equals("Label", StringComparison.OrdinalIgnoreCase))))
                {
                    preview.BlockingReasons.Add(
                        "Tag definitions cannot be safely selected: Label column is missing.");
                }

                if (options.SelectDelayProfiles)
                {
                    var delayColumns = new[]
                    {
                        "EnableUsenet", "EnableTorrent", "PreferredProtocol",
                        "UsenetDelay", "TorrentDelay", "Tags", "Order",
                        "BypassIfHighestQuality", "BypassIfAboveCustomFormatScore",
                        "MinimumCustomFormatScore"
                    };
                    var sourceFields = GetColumns(source, "DelayProfiles")
                        .Select(column => column.Name)
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);
                    var destinationFields = GetColumns(destination,
                            preview.Target == NativeBackupTargetManager.Series
                                ? "DelayProfiles" : "MovieDelayProfiles")
                        .Select(column => column.Name)
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);
                    if (delayColumns.Any(column =>
                        !sourceFields.Contains(column) || !destinationFields.Contains(column)))
                    {
                        preview.BlockingReasons.Add(
                            "Delay profiles cannot be selected: the source and destination schemas differ.");
                    }
                    else
                    {
                        var safeCount = source.ExecuteScalar<int>(
                            @"SELECT COUNT(*) FROM ""DelayProfiles""
                              WHERE ""Tags"" = '[]' AND
                                (""EnableUsenet"" = 1 OR ""EnableTorrent"" = 1) AND
                                ""UsenetDelay"" BETWEEN 0 AND 43200 AND
                                ""TorrentDelay"" BETWEEN 0 AND 43200 AND
                                ""BypassIfAboveCustomFormatScore"" = 0 AND
                                ""PreferredProtocol"" IN (1,2)");
                        var section = preview.Sections.FirstOrDefault(item =>
                            item.Name == "Delay Profiles");
                        if (section != null)
                        {
                            section.Note = safeCount + " of " +
                                section.SourceCount + " delay policies are safe and untagged; " +
                                "duplicates will be skipped.";
                        }
                    }
                }

                preview.Warnings.Add(
                    "NON-DESTRUCTIVE SETTINGS IMPORT: existing Series and Movies libraries, " +
                    "paths, file records and existing settings remain untouched. " +
                    "Sections with matching labels are skipped.");
                if (options.SelectReleaseProfiles)
                {
                    preview.Warnings.Add(
                        "Imported release profiles are DISABLED until reviewed, and source " +
                        "indexer/tag associations are cleared to prevent mismatching IDs. " +
                        "Enable each imported profile explicitly after reviewing it.");
                }

                if (options.SelectDelayProfiles)
                {
                    preview.Warnings.Add(
                        "Safe imported delay profiles are quarantined behind a newly " +
                        "created destination-only review tag. They will not apply to existing " +
                        "titles until you explicitly assign that tag to media.");
                }

                if (options.SelectTagDefinitions)
                {
                    preview.Warnings.Add(
                        "New tag definitions are added with new destination IDs. " +
                        "Existing title, indexer and profile tag associations are never changed.");
                }

                preview.CanImport =
                    preview.SourceDatabaseHealthy &&
                    preview.Target != NativeBackupTargetManager.None &&
                    preview.BlockingReasons.Empty();
                return preview;
            }

            foreach (var section in preview.Sections)
            {
                if (section.Name == "Overview Filters" ||
                    (section.Name == "Release Profiles" &&
                     preview.Target == NativeBackupTargetManager.Movies))
                {
                    section.Supported = false;
                    section.Note = "Available through non-destructive selective import.";
                    continue;
                }

                if (section.Name == "Tags" &&
                    !options.IncludeProviders && !options.IncludeTags)
                {
                    section.Supported = false;
                    section.Note = "Source tags excluded; title tag references are cleared.";
                }

                if ((!options.IncludeProviders && section.Name is "Indexers" or "Download Clients" or
                     "Remote Path Mappings" or "Import Lists" or "Import List Exclusions" or
                     "Connections" or "Metadata Providers") ||
                    (!options.IncludeConfiguration && section.Name is "Naming" or "Release Profiles" or
                     "Delay Profiles" or "Auto Tagging"))
                {
                    section.Supported = false;
                    section.Note = "Excluded by your import options.";
                }
            }

            preview.Warnings.Add(
                "Native Config.xml is intentionally not imported. Media Vision authentication, API keys, ports, UI, backup, update, proxy, and application-shell settings are preserved.");
            preview.Warnings.Add(
                "Library records and registered media-file rows are imported directly into the target manager. Media Vision does not scan, move, rename, copy, delete, or otherwise touch media files during native backup import.");
            if (options.OverwriteTarget && !options.IncludeProviders && !options.IncludeTags)
            {
                preview.Warnings.Add(
                    "Existing provider settings and tag definitions are preserved, " +
                    "but imported titles' tag associations are reset to avoid attaching " +
                    "source tag IDs to unrelated existing provider tags.");
            }

            preview.Warnings.Add(options.IncludeProviders || options.IncludeTags
                ? "Source tag definitions and title tag references will replace the selected manager's tags."
                : "Source tags are excluded and imported titles have no source tag references.");
            preview.Warnings.Add(options.IncludeProviders
                ? "Provider definitions, including stored credentials, will be imported for this manager. Review and test them after restart."
                : "Provider definitions and credentials will not be imported. Configure indexers, download clients and notifications separately.");
            preview.Warnings.Add(options.IncludeConfiguration
                ? "Other supported manager configuration and naming settings will be imported."
                : "Optional manager configuration and naming settings will not be imported.");
            preview.Warnings.Add(
                "Native root and library paths are preserved unless explicitly remapped during preview/import. Registered media-file relative paths and Download Client Remote Path Mapping values are preserved. Make each reviewed target path available to Media Vision before normal refresh, download, rename, or import operations.");
            preview.Warnings.Add(
                "History, blocklist, transient queues, scheduled tasks, command history, application update history, and native users are not imported in this pass.");

            preview.CanImport =
                preview.SourceDatabaseHealthy &&
                preview.Target != NativeBackupTargetManager.None &&
                preview.BlockingReasons.Empty();

            return preview;
        }

        private sealed class NativeSourceIdentity
        {
            public string Title { get; init; }
            public string ImdbId { get; init; }
            public int ProviderId { get; init; }
            public string FolderPath { get; init; }
            public int Year { get; init; }
        }

        private void BuildIdentityReview(
            SQLiteConnection source,
            NativeBackupImportPreview preview)
        {
            // Read only this backup's own manager. Never resolve across managers
            // or replace source IDs from a title/year guess.
            var identities = new List<NativeSourceIdentity>();
            if (preview.Target == NativeBackupTargetManager.Series &&
                TableExists(source, "Series"))
            {
                foreach (var row in ReadRows(source, "Series"))
                {
                    identities.Add(new NativeSourceIdentity
                    {
                        Title = GetString(row, "Title", string.Empty),
                        ImdbId = GetString(row, "ImdbId", string.Empty)?.Trim(),
                        ProviderId = GetInt(row, "TvdbId", 0),
                        FolderPath = GetString(row, "Path", string.Empty)
                    });
                }
            }
            else if (preview.Target == NativeBackupTargetManager.Movies &&
                     TableExists(source, "Movies"))
            {
                var metadata = TableExists(source, "MovieMetadata")
                    ? ReadRows(source, "MovieMetadata")
                        .Where(row => GetInt(row, "Id", 0) > 0)
                        .ToDictionary(row => GetInt(row, "Id", 0))
                    : new Dictionary<int, IDictionary<string, object>>();

                foreach (var row in ReadRows(source, "Movies"))
                {
                    var metadataId = GetInt(row, "MovieMetadataId", 0);
                    var details = metadata.TryGetValue(metadataId, out var found)
                        ? found : row;
                    identities.Add(new NativeSourceIdentity
                    {
                        Title = GetString(
                            details,
                            "Title",
                            GetString(row, "Title", string.Empty)),
                        ImdbId = GetString(
                            details,
                            "ImdbId",
                            GetString(row, "ImdbId", string.Empty))?.Trim(),
                        ProviderId = GetInt(
                            details,
                            "TmdbId",
                            GetInt(row, "TmdbId", 0)),
                        FolderPath = GetString(row, "Path", string.Empty),
                        Year = GetInt(details, "Year", 0)
                    });
                }
            }

            var summary = new NativeBackupIdentitySummary { Total = identities.Count };
            var imdbDuplicates = identities
                .Where(item => !string.IsNullOrWhiteSpace(item.ImdbId))
                .GroupBy(item => item.ImdbId, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var providerDuplicates = identities
                .Where(item => item.ProviderId > 0)
                .GroupBy(item => item.ProviderId)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToHashSet();

            foreach (var item in identities)
            {
                var reasons = new List<string>();

                // Sonarr TVDb / Radarr TMDb is the source-of-truth.
                // Missing secondary IMDb does NOT require matching or
                // hold up a native database import.
                if (item.ProviderId <= 0)
                {
                    reasons.Add("Primary provider ID missing; original record preserved");
                }

                if (string.IsNullOrWhiteSpace(item.ImdbId))
                {
                    summary.ImdbMissing++;
                }
                else
                {
                    summary.ImdbPresent++;
                    if (!System.Text.RegularExpressions.Regex.IsMatch(
                            item.ImdbId,
                            @"^tt[0-9]{7,10}$",
                            System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                    {
                        summary.ImdbInvalid++;
                    }

                    if (imdbDuplicates.Contains(item.ImdbId))
                    {
                        summary.DuplicateImdb++;
                    }
                }

                if (item.ProviderId > 0 && providerDuplicates.Contains(item.ProviderId))
                {
                    summary.DuplicateProvider++;
                    reasons.Add("Primary provider ID occurs on multiple source records");
                }

                // Movie folder year is a diagnostic only: it must never
                // override Radarr metadata or delete/relocate any files.
                if (preview.Target == NativeBackupTargetManager.Movies &&
                    item.Year >= 1900 && item.Year <= 2100)
                {
                    var basename = (item.FolderPath ?? string.Empty)
                        .Replace('\\', '/').TrimEnd('/').Split('/').LastOrDefault()
                        ?? string.Empty;
                    var match = System.Text.RegularExpressions.Regex.Match(
                        basename, @"(?:^|[\s(])(?<year>(?:19|20)[0-9]{2})\)?\s*$");
                    if (match.Success &&
                        int.TryParse(match.Groups["year"].Value, out var folderYear) &&
                        folderYear != item.Year)
                    {
                        summary.FolderYearConflict++;

                        // Bound UI output but include all differences seen in real Radarr QA.
                        if (summary.FolderYearWarnings.Count < 250)
                        {
                            summary.FolderYearWarnings.Add(new NativeBackupFolderYearWarning
                            {
                                Title = item.Title,
                                ProviderId = item.ProviderId,
                                FolderYear = folderYear,
                                MetadataYear = item.Year
                            });
                        }
                    }
                }

                if (reasons.Count == 0)
                {
                    continue;
                }

                summary.ReviewCount++;
                if (summary.ReviewItems.Count < 50)
                {
                    summary.ReviewItems.Add(new NativeBackupIdentityReviewItem
                    {
                        Title = item.Title,
                        ImdbId = item.ImdbId,
                        ProviderId = item.ProviderId,
                        Reason = string.Join("; ", reasons)
                    });
                }
            }

            preview.IdentitySummary = summary;
            if (summary.ReviewCount > 0)
            {
                preview.Warnings.Add(
                    $"{summary.ReviewCount} {preview.Target} native source records " +
                    "have missing or repeated canonical TVDb/TMDb IDs. " +
                    "All imported records and original IDs are preserved; " +
                    "no provider lookup or title matching is performed. " +
                    "Optional IMDb IDs and movie-folder years are diagnostic only.");
            }
        }

        private void BuildSeriesSections(
            SQLiteConnection source,
            NativeBackupImportPreview preview)
        {
            AddSection(preview, "Series Library", source, "Series");
            AddSection(preview, "Episodes", source, "Episodes");
            AddSection(preview, "Episode Files", source, "EpisodeFiles");
            AddSection(preview, "Root Folders", source, "RootFolders");
            AddSection(preview, "Quality Profiles", source, "QualityProfiles");
            AddSection(preview, "Quality Definitions", source, "QualityDefinitions");
            AddSection(preview, "Custom Formats", source, "CustomFormats");
            AddSection(preview, "Naming", source, "NamingConfig");
            AddSection(preview, "Indexers", source, "Indexers");
            AddSection(preview, "Download Clients", source, "DownloadClients");
            AddSection(preview, "Remote Path Mappings", source, "RemotePathMappings");
            AddSection(preview, "Import Lists", source, "ImportLists");
            AddSection(preview, "Connections", source, "Notifications");
            AddSection(preview, "Metadata Providers", source, "Metadata");
            AddSection(preview, "Tags", source, "Tags");
            AddSection(preview, "Release Profiles", source, "ReleaseProfiles");
            AddSection(preview, "Overview Filters", source, "CustomFilters");
            AddSection(preview, "Delay Profiles", source, "DelayProfiles");
            AddSection(preview, "Import List Exclusions", source, "ImportListExclusions");
            AddSection(preview, "Auto Tagging", source, "AutoTagging");
        }

        private void BuildMovieSections(
            SQLiteConnection source,
            NativeBackupImportPreview preview)
        {
            AddSection(preview, "Movie Library", source, "Movies");
            AddSection(preview, "Movie Files", source, "MovieFiles");
            AddSection(preview, "Root Folders", source, "RootFolders");
            AddSection(preview, "Quality Profiles", source, "QualityProfiles");
            AddSection(preview, "Delay Profiles", source, "DelayProfiles");
            AddSection(preview, "Quality Definitions", source, "QualityDefinitions");
            AddSection(preview, "Custom Formats", source, "CustomFormats");
            AddSection(preview, "Naming", source, "NamingConfig");
            AddSection(preview, "Indexers", source, "Indexers");
            AddSection(preview, "Release Profiles", source, "ReleaseProfiles");
            AddSection(preview, "Overview Filters", source, "CustomFilters");
            AddSection(preview, "Download Clients", source, "DownloadClients");
            AddSection(preview, "Remote Path Mappings", source, "RemotePathMappings");
            AddSection(preview, "Import Lists", source, "ImportLists");
            AddSection(preview, "Connections", source, "Notifications");
            AddSection(preview, "Metadata Providers", source, "Metadata");
            AddSection(preview, "Tags", source, "Tags");
            AddSection(
                preview,
                "Import List Exclusions",
                source,
                TableExists(source, "ImportExclusions")
                    ? "ImportExclusions"
                    : "ImportListExclusions");

            preview.Warnings.Add(
                "Native Radarr collections, credits, alternative titles, translations, history, and transient pending/status rows are not imported in this pass. Movies and registered MovieFiles are imported.");
        }

        private static void ClearReplacedManager(
            IDbConnection destination,
            IDbTransaction transaction,
            NativeBackupTargetManager target,
            NativeBackupImportOptions options)
        {
            // Every deletion is in the same SQLite transaction as imported rows.
            // Do not clear shared runtime, shell, update, or opposite-manager tables.
            if (target == NativeBackupTargetManager.Series)
            {
                foreach (var table in new[]
                {
                    "History", "Blocklist", "PendingReleases", "ExtraFiles",
                    "SeriesMetadataTitleReviewQueue", "SeriesMetadataTitleVerifiedMappings",
                    "SeriesProviderMissingEvidence",
                    "AlternateTitles", "Episodes", "EpisodeFiles", "Series",
                    "QualityProfileQualityRanks", "QualityProfiles",
                    "CustomFormats", "QualityDefinitions", "RootFolders"
                })
                {
                    ClearTable(destination, transaction, table);
                }

                if (options.IncludeProviders)
                {
                    foreach (var table in new[]
                    {
                        "IndexerStatus", "DownloadClientStatus",
                        "ImportListStatus", "ImportListItems",
                        "NotificationStatus", "MetadataFiles"
                    })
                    {
                        ClearTable(destination, transaction, table);
                    }
                }

                if (TableExists(destination, "DownloadHistory"))
                {
                    destination.Execute(
                        "DELETE FROM \"DownloadHistory\" WHERE \"SeriesId\" > 0",
                        transaction: transaction);
                }
            }
            else if (target == NativeBackupTargetManager.Movies)
            {
                foreach (var table in new[]
                {
                    "MovieCollectionMembers", "MovieCredits", "MovieAlternateTitles",
                    "MovieExtraFiles", "MovieBlocklist", "MoviePendingReleases",
                    "MovieFiles", "Movies", "MovieCollections", "MovieQualityProfiles",
                    "MovieCustomFormats", "MovieQualityDefinitions", "MovieRootFolders"
                })
                {
                    ClearTable(destination, transaction, table);
                }

                if (options.IncludeProviders)
                {
                    foreach (var table in new[]
                    {
                        "MovieIndexerStatus", "MovieDownloadClientStatus",
                        "MovieImportListItems", "MovieImportListStatus",
                        "MovieNotificationStatus", "MovieMetadataFiles"
                    })
                    {
                        ClearTable(destination, transaction, table);
                    }
                }

                if (TableExists(destination, "DownloadHistory"))
                {
                    destination.Execute(
                        "DELETE FROM \"DownloadHistory\" WHERE \"MovieId\" > 0",
                        transaction: transaction);
                }
            }
            else
            {
                throw new NativeBackupImportException(
                    HttpStatusCode.BadRequest,
                    "Cannot overwrite an unrecognized manager.");
            }
        }

        private NativeBackupImportResult ImportSeries(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            NativeBackupImportPreview preview,
            IReadOnlyList<NativeBackupRootPathMapping> rootPathMappings,
            NativeBackupImportOptions options)
        {
            var imported = ImportTableCopies(
                source,
                destination,
                transaction,
                preview,
                SeriesTableCopies,
                options);

            ApplyRootFolderMappings(
                destination,
                transaction,
                "RootFolders",
                rootPathMappings);

            imported += CopyCommonTable(
                source,
                destination,
                transaction,
                "Series",
                "Series");

            if (!options.IncludeProviders && !options.IncludeTags &&
                GetColumns(destination, "Series").Any(column =>
                    column.Name.Equals("Tags", StringComparison.OrdinalIgnoreCase)))
            {
                destination.Execute(
                    "UPDATE \"Series\" SET \"Tags\" = '[]'",
                    transaction: transaction);
            }

            ApplySeriesPathMappings(
                source,
                destination,
                transaction,
                rootPathMappings);

            destination.Execute(
                @"UPDATE ""Series""
                  SET ""MetadataSource"" =
                      CASE
                          WHEN ""TvdbId"" > 0 THEN @Tvdb
                          WHEN ""ImdbId"" IS NOT NULL AND trim(""ImdbId"") <> '' THEN @Imdb
                          ELSE @Tvdb
                      END",
                new
                {
                    Imdb = (int)SeriesMetadataSource.Imdb,
                    Tvdb = (int)SeriesMetadataSource.Tvdb
                },
                transaction);

            NativeImportProgressContext.Report("Migrating Series episode-file links", 67);
            imported += CopyCommonTable(
                source,
                destination,
                transaction,
                "EpisodeFiles",
                "EpisodeFiles");
            NativeImportProgressContext.Report("Migrating Series episodes", 83);
            imported += CopyCommonTable(
                source,
                destination,
                transaction,
                "Episodes",
                "Episodes");

            if (TableExists(destination, "Episodes") &&
                GetColumns(destination, "Episodes").Any(column =>
                    column.Name.Equals("ForeignId", StringComparison.OrdinalIgnoreCase)))
            {
                destination.Execute(
                    @"UPDATE ""Episodes""
                      SET ""ForeignId"" = CAST(""TvdbId"" AS TEXT)
                      WHERE (""ForeignId"" IS NULL OR trim(""ForeignId"") = '')
                        AND ""TvdbId"" > 0",
                    transaction: transaction);
            }

            if (options.IncludeConfiguration)
            {
                imported += ImportOptionalSection(
                    destination,
                    transaction,
                    preview,
                    "Series configuration",
                    () => ImportSeriesConfig(
                        source,
                        destination,
                        transaction));
            }

            return new NativeBackupImportResult
            {
                Source = NativeBackupSourceType.Sonarr,
                Target = NativeBackupTargetManager.Series,
                RestartRequired = true,
                ImportedItems = imported,
                SkippedItems = preview.SkippedItems,
                Warnings = preview.Warnings.ToList()
            };
        }

        private NativeBackupImportResult ImportMovies(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            NativeBackupImportPreview preview,
            IReadOnlyList<NativeBackupRootPathMapping> rootPathMappings,
            NativeBackupImportOptions options)
        {
            var imported = ImportTableCopies(
                source,
                destination,
                transaction,
                preview,
                MovieTableCopies,
                options);

            ApplyRootFolderMappings(
                destination,
                transaction,
                "MovieRootFolders",
                rootPathMappings);

            var roots = ReadRootFolders(source);

            NativeImportProgressContext.Report("Migrating Movie identity records", 62);
            imported += ImportRadarrMovies(
                source,
                destination,
                transaction,
                roots,
                rootPathMappings);

            if (!options.IncludeProviders && !options.IncludeTags &&
                GetColumns(destination, "Movies").Any(column =>
                    column.Name.Equals("Tags", StringComparison.OrdinalIgnoreCase)))
            {
                destination.Execute(
                    "UPDATE \"Movies\" SET \"Tags\" = '[]'",
                    transaction: transaction);
            }

            NativeImportProgressContext.Report("Migrating Movie file links", 84);
            imported += CopyCommonTable(
                source,
                destination,
                transaction,
                "MovieFiles",
                "MovieFiles");

            if (options.IncludeProviders)
            {
                imported += ImportOptionalSection(
                    destination,
                    transaction,
                    preview,
                    "Movie Import Lists",
                    () => ImportRadarrImportLists(
                        source,
                        destination,
                        transaction,
                        roots));

                imported += ImportOptionalSection(
                    destination,
                    transaction,
                    preview,
                    "Movie Import List Exclusions",
                    () => ImportRadarrExclusions(
                        source,
                        destination,
                        transaction,
                        ReadRadarrMetadataIdentityMap(source)));
            }

            if (options.IncludeConfiguration)
            {
                imported += ImportOptionalSection(
                    destination,
                    transaction,
                    preview,
                    "Movie configuration",
                    () => ImportMovieConfig(
                        source,
                        destination,
                        transaction));
            }

            return new NativeBackupImportResult
            {
                Source = NativeBackupSourceType.Radarr,
                Target = NativeBackupTargetManager.Movies,
                RestartRequired = true,
                ImportedItems = imported,
                SkippedItems = preview.SkippedItems,
                Warnings = preview.Warnings.ToList()
            };
        }

        private NativeBackupImportResult ImportSelectedSettings(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            NativeBackupImportPreview preview,
            NativeBackupImportOptions options)
        {
            return NativeSelectiveSettingsImporter.Import(
                source, destination, transaction, preview, options);
        }

        private int ImportTableCopies(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            NativeBackupImportPreview preview,
            IReadOnlyList<TableCopySpec> specs,
            NativeBackupImportOptions options)
        {
            var imported = 0;

            foreach (var spec in specs)
            {
                if (((IsProviderTable(spec.SourceTable) ||
                      (spec.SourceTable == "Tags" && options.OverwriteTarget)) &&
                    !options.IncludeProviders && !options.IncludeTags) ||
                    (IsConfigurationTable(spec.SourceTable) && !options.IncludeConfiguration))
                {
                    continue;
                }

                if (spec.RequiredForLibrary)
                {
                    imported += CopyCommonTable(
                        source,
                        destination,
                        transaction,
                        spec.SourceTable,
                        spec.DestinationTable);
                    continue;
                }

                imported += ImportOptionalSection(
                    destination,
                    transaction,
                    preview,
                    spec.DestinationTable,
                    () => CopyCommonTable(
                        source,
                        destination,
                        transaction,
                        spec.SourceTable,
                        spec.DestinationTable));
            }

            return imported;
        }

        private static bool IsProviderTable(string table)
        {
            return table is "Indexers" or "DownloadClients" or "RemotePathMappings" or
                "ImportLists" or "ImportListExclusions" or "Notifications" or "Metadata";
        }

        private static bool IsConfigurationTable(string table)
        {
            return table is "NamingConfig" or "ReleaseProfiles" or "DelayProfiles" or
                "AutoTagging";
        }

        private int ImportOptionalSection(
            IDbConnection destination,
            IDbTransaction transaction,
            NativeBackupImportPreview preview,
            string sectionName,
            Func<int> import)
        {
            var savepoint =
                "native_optional_" +
                Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);

            destination.Execute(
                $"SAVEPOINT {savepoint}",
                transaction: transaction);

            try
            {
                var count = import();

                destination.Execute(
                    $"RELEASE SAVEPOINT {savepoint}",
                    transaction: transaction);

                return count;
            }
            catch (Exception ex)
                when (ex is SQLiteException ||
                      ex is NativeBackupImportException)
            {
                destination.Execute(
                    $"ROLLBACK TO SAVEPOINT {savepoint}",
                    transaction: transaction);
                destination.Execute(
                    $"RELEASE SAVEPOINT {savepoint}",
                    transaction: transaction);

                preview.Warnings.Add(
                    $"Skipped {sectionName}: {ex.Message}");
                _logger.Warn(
                    ex,
                    "Skipping optional native backup section {0}",
                    sectionName);

                return 0;
            }
        }

        private int ImportRadarrMovies(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            IReadOnlyList<RootFolderRow> roots,
            IReadOnlyList<NativeBackupRootPathMapping> rootPathMappings)
        {
            if (!TableExists(source, "Movies"))
            {
                return 0;
            }

            ClearTable(destination, transaction, "Movies");

            var metadataById =
                TableExists(source, "MovieMetadata")
                    ? ReadRows(source, "MovieMetadata")
                        .Where(row => GetInt(row, "Id", 0) > 0)
                        .ToDictionary(
                            row => GetInt(row, "Id", 0),
                            row => row)
                    : new Dictionary<int, IDictionary<string, object>>();

            var count = 0;

            foreach (var movieRow in ReadRows(source, "Movies"))
            {
                var movieMetadataId =
                    GetInt(movieRow, "MovieMetadataId", 0);

                var metadataRow =
                    movieMetadataId > 0 &&
                    metadataById.TryGetValue(
                        movieMetadataId,
                        out var foundMetadata)
                        ? foundMetadata
                        : movieRow;

                // Radarr is authoritative. Keep its secondary IMDb ID
                // verbatim, including a non-standard value; do not
                // silently correct, discard or title-rematch it.
                var imdbId = GetString(
                    metadataRow,
                    "ImdbId",
                    GetString(movieRow, "ImdbId", null));
                var tmdbId = GetInt(
                    metadataRow,
                    "TmdbId",
                    GetInt(movieRow, "TmdbId", 0));
                var title = GetString(
                    metadataRow,
                    "Title",
                    GetString(movieRow, "Title", string.Empty));
                var rootPath =
                    GetString(movieRow, "RootFolderPath", null);
                var rootId =
                    FindRootFolderId(roots, rootPath);

                InsertRow(
                    destination,
                    transaction,
                    "Movies",
                    new Dictionary<string, object>
                    {
                        ["Id"] = GetInt(movieRow, "Id", 0),
                        ["ImdbId"] =
                            imdbId.IsNullOrWhiteSpace()
                                ? null
                                : imdbId,
                        ["TmdbId"] = tmdbId,

                        // Radarr's TMDb ID is authoritative, even when
                        // an IMDb identifier is also present. Do not
                        // title-match or silently replace either ID.
                        ["MetadataSource"] =
                            tmdbId > 0
                                ? (int)MovieMetadataSource.Tmdb
                                : (int)MovieMetadataSource.Imdb,
                        ["Title"] = title,
                        ["OriginalTitle"] =
                            GetString(
                                metadataRow,
                                "OriginalTitle",
                                title),
                        ["CleanTitle"] =
                            GetString(
                                metadataRow,
                                "CleanTitle",
                                title),
                        ["SortTitle"] =
                            GetString(
                                metadataRow,
                                "SortTitle",
                                title),
                        ["Year"] =
                            GetInt(metadataRow, "Year", 0),
                        ["Runtime"] =
                            GetInt(metadataRow, "Runtime", 0),
                        ["Overview"] =
                            GetObject(metadataRow, "Overview"),
                        ["Status"] =
                            GetInt(metadataRow, "Status", 1),
                        ["MinimumAvailability"] =
                            GetInt(movieRow, "MinimumAvailability", 3),
                        ["InCinemas"] =
                            GetObject(metadataRow, "InCinemas"),
                        ["PhysicalRelease"] =
                            GetObject(metadataRow, "PhysicalRelease"),
                        ["DigitalRelease"] =
                            GetObject(metadataRow, "DigitalRelease"),
                        ["Genres"] =
                            GetString(
                                metadataRow,
                                "Genres",
                                "[]"),
                        ["Images"] =
                            GetString(
                                metadataRow,
                                "Images",
                                "[]"),
                        ["Monitored"] =
                            GetBool(movieRow, "Monitored", true),
                        ["Path"] =
                            MapLibraryPath(
                                GetString(movieRow, "Path", null),
                                rootPathMappings),
                        ["Added"] =
                            GetObject(movieRow, "Added") ??
                            DateTime.UtcNow,
                        ["LastInfoSync"] =
                            GetObject(metadataRow, "LastInfoSync"),
                        ["RootFolderId"] = rootId,
                        ["QualityProfileId"] =
                            GetInt(
                                movieRow,
                                "QualityProfileId",
                                GetInt(movieRow, "ProfileId", 0)),
                        ["Tags"] =
                            GetString(
                                movieRow,
                                "Tags",
                                "[]")
                    });

                count++;
            }

            return count;
        }

        private int ImportSeriesConfig(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction)
        {
            if (!TableExists(source, "Config"))
            {
                return 0;
            }

            var sourceConfig = ReadConfig(source);
            var count = 0;

            foreach (var key in SeriesConfigKeys)
            {
                if (!sourceConfig.TryGetValue(key, out var value))
                {
                    continue;
                }

                destination.Execute(
                    "DELETE FROM \"Config\" WHERE lower(\"Key\") = lower(@Key)",
                    new { Key = key },
                    transaction);

                destination.Execute(
                    "INSERT INTO \"Config\" (\"Key\", \"Value\") VALUES (@Key, @Value)",
                    new { Key = key, Value = value },
                    transaction);

                count++;
            }

            return count;
        }

        private int ImportMovieConfig(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction)
        {
            if (!TableExists(source, "Config"))
            {
                return 0;
            }

            var config = ReadConfig(source);
            var count = 0;

            var indexerConfig = new Dictionary<string, object>
            {
                ["MinimumAge"] = GetInt(config, "MinimumAge", 0),
                ["Retention"] = GetInt(config, "Retention", 0),
                ["MaximumSize"] = GetInt(config, "MaximumSize", 0),
                ["RssSyncInterval"] = GetInt(config, "RssSyncInterval", 15),

                // Native Sonarr/Radarr imports do not inherit Series RSS recovery
                // preferences. New Movies always start explicitly disabled.
                ["AutoRssGapRecovery"] = false,
                ["RssGapRecoveryMaxSearches"] = 5,
                ["RssGapRecoveryCooldownMinutes"] = 180,
                ["RssGapRecoveryAutoGrab"] = false,
                ["PreferIndexerFlags"] =
                    GetBool(config, "PreferIndexerFlags", false),
                ["AvailabilityDelay"] =
                    GetInt(config, "AvailabilityDelay", 0),
                ["AllowHardcodedSubs"] =
                    GetBool(config, "AllowHardcodedSubs", false),
                ["WhitelistedHardcodedSubs"] =
                    GetString(config, "WhitelistedHardcodedSubs", string.Empty)
            };

            count += ReplaceSingleRow(
                destination,
                transaction,
                "MovieIndexerConfig",
                indexerConfig);

            var downloadConfig = new Dictionary<string, object>
            {
                ["EnableCompletedDownloadHandling"] =
                    GetBool(config, "EnableCompletedDownloadHandling", true),
                ["CopyUsingHardlinks"] =
                    GetBool(config, "CopyUsingHardlinks", true),
                ["AutoRedownloadFailed"] =
                    GetBool(config, "AutoRedownloadFailed", true),
                ["AutoRedownloadFailedFromInteractiveSearch"] =
                    GetBool(
                        config,
                        "AutoRedownloadFailedFromInteractiveSearch",
                        true)
            };

            count += ReplaceSingleRow(
                destination,
                transaction,
                "MovieDownloadConfig",
                downloadConfig);

            var mediaConfig = new Dictionary<string, object>
            {
                ["CreateEmptyMovieFolders"] =
                    GetBool(config, "CreateEmptyMovieFolders", false),
                ["DeleteEmptyFolders"] =
                    GetBool(config, "DeleteEmptyFolders", false),
                ["AutoUnmonitorPreviouslyDownloadedMovies"] =
                    GetBool(
                        config,
                        "AutoUnmonitorPreviouslyDownloadedMovies",
                        false),
                ["EnableMediaInfo"] =
                    GetBool(config, "EnableMediaInfo", true),
                ["ImportExtraFiles"] =
                    GetBool(config, "ImportExtraFiles", false),
                ["ExtraFileExtensions"] =
                    GetString(config, "ExtraFileExtensions", "srt"),
                ["UseScriptImport"] =
                    GetBool(config, "UseScriptImport", false),
                ["ScriptImportPath"] =
                    GetString(config, "ScriptImportPath", string.Empty),
                ["SkipFreeSpaceCheckWhenImporting"] =
                    GetBool(config, "SkipFreeSpaceCheckWhenImporting", false),
                ["MinimumFreeSpaceWhenImporting"] =
                    GetInt(config, "MinimumFreeSpaceWhenImporting", 100),
                ["RescanAfterRefresh"] =
                    GetInt(config, "RescanAfterRefresh", 0),
                ["RecycleBin"] =
                    GetString(config, "RecycleBin", string.Empty),
                ["RecycleBinCleanupDays"] =
                    GetInt(config, "RecycleBinCleanupDays", 7),
                ["SetPermissionsLinux"] =
                    GetBool(config, "SetPermissionsLinux", false),
                ["ChmodFolder"] =
                    GetString(config, "ChmodFolder", "755"),
                ["ChownGroup"] =
                    GetString(config, "ChownGroup", string.Empty)
            };

            count += ReplaceSingleRow(
                destination,
                transaction,
                "MovieMediaManagementConfig",
                mediaConfig);

            var qualityConfig = new Dictionary<string, object>
            {
                ["DownloadPropersAndRepacks"] =
                    GetEnumValue(
                        config,
                        "DownloadPropersAndRepacks",
                        new Dictionary<string, int>(
                            StringComparer.OrdinalIgnoreCase)
                        {
                            ["preferAndUpgrade"] = 0,
                            ["doNotUpgrade"] = 1,
                            ["doNotPrefer"] = 2
                        },
                        0)
            };

            count += ReplaceSingleRow(
                destination,
                transaction,
                "MovieQualityConfig",
                qualityConfig);

            var importListConfig = new Dictionary<string, object>
            {
                ["CleanLibraryLevel"] =
                    GetEnumValue(
                        config,
                        "ListSyncLevel",
                        new Dictionary<string, int>(
                            StringComparer.OrdinalIgnoreCase)
                        {
                            ["disabled"] = 0,
                            ["logOnly"] = 1,
                            ["keepAndUnmonitor"] = 2,
                            ["removeAndKeep"] = 3,
                            ["removeAndDelete"] = 4
                        },
                        0)
            };

            count += ReplaceSingleRow(
                destination,
                transaction,
                "MovieImportListConfig",
                importListConfig);

            return count;
        }

        private int ImportRadarrImportLists(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            IReadOnlyList<RootFolderRow> roots)
        {
            if (!TableExists(source, "ImportLists"))
            {
                return 0;
            }

            ClearTable(destination, transaction, "MovieImportLists");

            var rows = ReadRows(source, "ImportLists");
            var count = 0;

            foreach (var row in rows)
            {
                var rootPath = GetString(row, "RootFolderPath", null);
                var rootId = FindRootFolderId(roots, rootPath);

                if (rootId <= 0)
                {
                    _logger.Warn(
                        "Skipping native Radarr Import List {0}: root folder path {1} was not found",
                        GetString(row, "Name", "Unnamed"),
                        rootPath);
                    continue;
                }

                var enabled = GetBool(row, "Enabled", true);
                var enableAuto = GetBool(row, "EnableAuto", true);
                var monitor = GetInt(row, "Monitor", 0);

                InsertRow(
                    destination,
                    transaction,
                    "MovieImportLists",
                    new Dictionary<string, object>
                    {
                        ["Id"] = GetInt(row, "Id", 0),
                        ["Name"] = GetString(row, "Name", "Imported List"),
                        ["Implementation"] =
                            GetString(row, "Implementation", string.Empty),
                        ["Settings"] =
                            GetObject(row, "Settings"),
                        ["ConfigContract"] =
                            GetObject(row, "ConfigContract"),
                        ["EnableAutomaticAdd"] = enabled && enableAuto,
                        ["SearchOnAdd"] =
                            GetBool(row, "SearchOnAdd", false),
                        ["Monitored"] = monitor != 2,
                        ["MinimumAvailability"] =
                            GetInt(row, "MinimumAvailability", 3),
                        ["QualityProfileId"] =
                            GetInt(row, "QualityProfileId", 0),
                        ["RootFolderId"] = rootId,
                        ["Tags"] =
                            GetString(row, "Tags", "[]")
                    });

                count++;
            }

            return count;
        }

        private Dictionary<int, ImportedMovieIdentity>
            ReadRadarrMetadataIdentityMap(SQLiteConnection source)
        {
            var result = new Dictionary<int, ImportedMovieIdentity>();
            var rows = TableExists(source, "MovieMetadata")
                ? ReadRows(source, "MovieMetadata")
                : TableExists(source, "Movies")
                    ? ReadRows(source, "Movies")
                    : new List<IDictionary<string, object>>();

            foreach (var row in rows)
            {
                var tmdbId = GetInt(row, "TmdbId", 0);
                var imdbId = NormalizeImdbId(
                    GetString(row, "ImdbId", null));

                if (tmdbId <= 0 || imdbId.IsNullOrWhiteSpace())
                {
                    continue;
                }

                result[tmdbId] = new ImportedMovieIdentity
                {
                    ImdbId = imdbId,
                    TmdbId = tmdbId,
                    Title = GetString(row, "Title", string.Empty),
                    Year = GetInt(row, "Year", 0)
                };
            }

            return result;
        }

        private int ImportRadarrExclusions(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            IReadOnlyDictionary<int, ImportedMovieIdentity> tmdbToMovie)
        {
            var sourceTable =
                TableExists(source, "ImportExclusions")
                    ? "ImportExclusions"
                    : TableExists(source, "ImportListExclusions")
                        ? "ImportListExclusions"
                        : null;

            if (sourceTable == null)
            {
                return 0;
            }

            ClearTable(
                destination,
                transaction,
                "MovieImportListExclusions");

            var count = 0;

            foreach (var row in ReadRows(source, sourceTable))
            {
                var tmdbId =
                    GetInt(row, "TmdbId", 0);

                if (tmdbId <= 0 ||
                    !tmdbToMovie.TryGetValue(
                        tmdbId,
                        out var movie))
                {
                    continue;
                }

                InsertRow(
                    destination,
                    transaction,
                    "MovieImportListExclusions",
                    new Dictionary<string, object>
                    {
                        ["ImdbId"] = movie.ImdbId,
                        ["TmdbId"] = tmdbId,
                        ["Title"] =
                            GetString(
                                row,
                                "MovieTitle",
                                movie.Title),
                        ["Year"] =
                            GetInt(
                                row,
                                "MovieYear",
                                movie.Year)
                    });

                count++;
            }

            return count;
        }

        private int CopyCommonTable(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            string sourceTable,
            string destinationTable)
        {
            if (sourceTable.IsNullOrWhiteSpace() ||
                !TableExists(source, sourceTable) ||
                !TableExists(destination, destinationTable))
            {
                return 0;
            }

            var sourceColumns =
                GetColumns(source, sourceTable);
            var destinationColumns =
                GetColumns(destination, destinationTable);

            var common =
                destinationColumns
                    .Where(destinationColumn =>
                        sourceColumns.Any(sourceColumn =>
                            sourceColumn.Name.Equals(
                                destinationColumn.Name,
                                StringComparison.OrdinalIgnoreCase)))
                    .Select(destinationColumn =>
                        destinationColumn.Name)
                    .ToList();

            var sourceCount = TableCount(source, sourceTable);

            if (sourceCount > 0)
            {
                var missingRequired =
                    destinationColumns
                        .Where(column =>
                            !common.Contains(
                                column.Name,
                                StringComparer.OrdinalIgnoreCase) &&
                            column.NotNull &&
                            column.DefaultValue == null &&
                            !column.PrimaryKey)
                        .Select(column => column.Name)
                        .ToList();

                if (missingRequired.Any())
                {
                    throw new NativeBackupImportException(
                        HttpStatusCode.Conflict,
                        "Native backup table {0} cannot be mapped to {1}; required destination columns are missing from the source: {2}",
                        sourceTable,
                        destinationTable,
                        string.Join(", ", missingRequired));
                }
            }

            ClearTable(
                destination,
                transaction,
                destinationTable);

            if (sourceCount == 0)
            {
                return 0;
            }

            var sourceActualColumns =
                sourceColumns.ToDictionary(
                    column => column.Name,
                    column => column.Name,
                    StringComparer.OrdinalIgnoreCase);

            var selectColumns =
                common.Select(column =>
                    QuoteIdentifier(
                        sourceActualColumns[column]));

            // Stream source rows instead of materializing every episode and
            // EpisodeFile in memory. A real 50k-episode library previously
            // exhausted a 2 GiB test container before import completed.
            var rows = source.Query(
                    $"SELECT {string.Join(", ", selectColumns)} FROM {QuoteIdentifier(sourceTable)}",
                    buffered: false)
                .Cast<IDictionary<string, object>>();

            var copied = 0;
            foreach (var row in rows)
            {
                var values =
                    new Dictionary<string, object>(
                        StringComparer.OrdinalIgnoreCase);

                foreach (var column in common)
                {
                    values[column] =
                        GetObject(row, column);
                }

                InsertRow(
                    destination,
                    transaction,
                    destinationTable,
                    values);

                copied++;
                if (copied % 5000 == 0)
                {
                    NativeImportProgressContext.Report(
                        $"Migrating {destinationTable}: {copied}/{sourceCount} records",
                        destinationTable == "Episodes" ? 83 : 69);
                }
            }

            return copied;
        }

        private int ReplaceSingleRow(
            IDbConnection destination,
            IDbTransaction transaction,
            string table,
            Dictionary<string, object> values)
        {
            if (!TableExists(destination, table))
            {
                return 0;
            }

            ClearTable(destination, transaction, table);
            InsertRow(destination, transaction, table, values);
            return 1;
        }

        private void InsertRow(
            IDbConnection destination,
            IDbTransaction transaction,
            string table,
            IDictionary<string, object> values)
        {
            var parameters = new DynamicParameters();
            var columns = new List<string>();
            var parameterNames = new List<string>();
            var index = 0;

            foreach (var pair in values)
            {
                var parameterName = $"p{index++}";
                columns.Add(QuoteIdentifier(pair.Key));
                parameterNames.Add("@" + parameterName);
                parameters.Add(parameterName, pair.Value);
            }

            destination.Execute(
                $"INSERT INTO {QuoteIdentifier(table)} ({string.Join(", ", columns)}) VALUES ({string.Join(", ", parameterNames)})",
                parameters,
                transaction);
        }

        private List<string> GetSchemaBlockingReasons(
            IDbConnection source,
            IDbConnection destination,
            NativeBackupTargetManager target)
        {
            var reasons = new List<string>();
            var specs = target == NativeBackupTargetManager.Series
                ? SeriesTableCopies
                : MovieTableCopies;

            foreach (var spec in specs.Where(item => item.RequiredForLibrary))
            {
                reasons.AddRange(
                    GetTableMappingBlockingReasons(
                        source,
                        destination,
                        spec.SourceTable,
                        spec.DestinationTable));
            }

            if (target == NativeBackupTargetManager.Series)
            {
                foreach (var spec in new[]
                         {
                             new TableCopySpec("Series", "Series", true),
                             new TableCopySpec("EpisodeFiles", "EpisodeFiles", true),
                             new TableCopySpec("Episodes", "Episodes", true)
                         })
                {
                    reasons.AddRange(
                        GetTableMappingBlockingReasons(
                            source,
                            destination,
                            spec.SourceTable,
                            spec.DestinationTable));
                }
            }
            else if (target == NativeBackupTargetManager.Movies)
            {
                reasons.AddRange(
                    GetRadarrMovieMappingBlockingReasons(source));

                reasons.AddRange(
                    GetTableMappingBlockingReasons(
                        source,
                        destination,
                        "MovieFiles",
                        "MovieFiles"));
            }

            return reasons;
        }

        private static List<string> GetTableMappingBlockingReasons(
            IDbConnection source,
            IDbConnection destination,
            string sourceTable,
            string destinationTable)
        {
            var reasons = new List<string>();

            if (!TableExists(source, sourceTable))
            {
                reasons.Add(
                    $"Native backup is missing required library table {sourceTable}.");
                return reasons;
            }

            if (!TableExists(destination, destinationTable))
            {
                reasons.Add(
                    $"Media Vision is missing required target table {destinationTable}.");
                return reasons;
            }

            if (TableCount(source, sourceTable) == 0)
            {
                return reasons;
            }

            var sourceColumns = GetColumns(source, sourceTable);
            var destinationColumns =
                GetColumns(destination, destinationTable);
            var missingRequired =
                destinationColumns
                    .Where(destinationColumn =>
                        !sourceColumns.Any(sourceColumn =>
                            sourceColumn.Name.Equals(
                                destinationColumn.Name,
                                StringComparison.OrdinalIgnoreCase)) &&
                        destinationColumn.NotNull &&
                        destinationColumn.DefaultValue == null &&
                        !destinationColumn.PrimaryKey)
                    .Select(column => column.Name)
                    .ToList();

            if (missingRequired.Any())
            {
                reasons.Add(
                    $"Native backup table {sourceTable} cannot be mapped to {destinationTable}; required Media Vision columns are missing from the source: {string.Join(", ", missingRequired)}.");
            }

            return reasons;
        }

        private static List<string> GetRadarrMovieMappingBlockingReasons(
            IDbConnection source)
        {
            var reasons = new List<string>();

            if (!TableExists(source, "Movies"))
            {
                reasons.Add(
                    "Native Radarr backup is missing required library table Movies.");
                return reasons;
            }

            if (TableCount(source, "Movies") == 0)
            {
                return reasons;
            }

            var movieColumns =
                GetColumns(source, "Movies")
                    .Select(column => column.Name)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var required in
                     new[]
                     {
                         "Id",
                         "Monitored",
                         "Path",
                         "Added"
                     })
            {
                if (!movieColumns.Contains(required))
                {
                    reasons.Add(
                        $"Native Radarr Movies table is missing required column {required}.");
                }
            }

            var hasMetadataTable =
                TableExists(source, "MovieMetadata") &&
                movieColumns.Contains("MovieMetadataId");

            if (hasMetadataTable)
            {
                var metadataColumns =
                    GetColumns(source, "MovieMetadata")
                        .Select(column => column.Name)
                        .ToHashSet(
                            StringComparer.OrdinalIgnoreCase);

                foreach (var required in
                         new[]
                         {
                             "Id",
                             "TmdbId",
                             "Title"
                         })
                {
                    if (!metadataColumns.Contains(required))
                    {
                        reasons.Add(
                            $"Native Radarr MovieMetadata table is missing required column {required}.");
                    }
                }
            }
            else
            {
                foreach (var required in
                         new[]
                         {
                             "TmdbId",
                             "Title"
                         })
                {
                    if (!movieColumns.Contains(required))
                    {
                        reasons.Add(
                            $"Native Radarr Movies table is missing required metadata column {required}.");
                    }
                }
            }

            return reasons;
        }

        private List<string> GetTargetBlockingReasons(
            IDbConnection destination,
            NativeBackupTargetManager target,
            NativeBackupImportOptions options)
        {
            if (options.OverwriteTarget)
            {
                // Parked optimizer data is never altered by a database import.
                var optimizerTables = target == NativeBackupTargetManager.Series
                    ? new[] { "SeriesLibraryOptimizerJobs", "SeriesLibraryOptimizerExceptions" }
                    : new[] { "MovieLibraryOptimizerJobs", "MovieLibraryOptimizerExceptions" };

                if (optimizerTables.Any(table =>
                    TableExists(destination, table) && TableCount(destination, table) > 0))
                {
                    return new List<string>
                    {
                        "This manager has Library Optimizer records. " +
                        "Overwriting it would orphan protected optimizer state; stop and resolve those records separately."
                    };
                }

                return new List<string>();
            }

            var tables = target == NativeBackupTargetManager.Series
                ? new[]
                {
                    "Series",
                    "Episodes",
                    "EpisodeFiles",
                    "RootFolders",
                    "QualityProfiles",
                    "QualityProfileQualityRanks",
                    "QualityDefinitions",
                    "Indexers",
                    "DownloadClients",
                    "ImportLists",
                    "Notifications",
                    "Tags",
                    "CustomFormats"
                }
                : new[]
                {
                    "Movies",
                    "MovieFiles",
                    "MovieRootFolders",
                    "MovieQualityProfiles",
                    "MovieQualityDefinitions",
                    "MovieIndexers",
                    "MovieDownloadClients",
                    "MovieImportLists",
                    "MovieNotifications",
                    "MovieTags",
                    "MovieCustomFormats"
                };

            var protectedTables = tables.Where(table =>
                (options.IncludeProviders || table is not ("Indexers" or "DownloadClients" or
                    "ImportLists" or "Notifications" or "MovieIndexers" or
                    "MovieDownloadClients" or "MovieImportLists" or "MovieNotifications")));

            var populated =
                protectedTables
                    .Where(table =>
                        TableExists(destination, table) &&
                        TableCount(destination, table) > 0)
                    .Select(table =>
                        $"{table} ({TableCount(destination, table)})")
                    .ToList();

            if (populated.Empty())
            {
                return new List<string>();
            }

            return new List<string>
            {
                $"{target} must be empty before native backup import. Existing target state: {string.Join(", ", populated)}."
            };
        }

        private NativeBackupSourceType DetectSource(
            SQLiteConnection source)
        {
            var hasSeries =
                TableExists(source, "Series") &&
                TableExists(source, "Episodes");
            var hasMovies =
                TableExists(source, "Movies");

            if ((hasSeries && hasMovies) ||
                TableExists(source, "MovieRootFolders"))
            {
                return NativeBackupSourceType.MediaVision;
            }

            if (hasSeries)
            {
                return NativeBackupSourceType.Sonarr;
            }

            if (hasMovies)
            {
                return NativeBackupSourceType.Radarr;
            }

            return NativeBackupSourceType.Unknown;
        }

        private NativeBackupPackage OpenPackage(
            string backupPath)
        {
            if (!_diskProvider.FileExists(backupPath))
            {
                throw new NativeBackupImportException(
                    HttpStatusCode.NotFound,
                    "Native backup file was not found.");
            }

            var extension =
                Path.GetExtension(backupPath);

            if (extension.Equals(
                    ".db",
                    StringComparison.OrdinalIgnoreCase))
            {
                return new NativeBackupPackage(
                    backupPath,
                    null,
                    null,
                    false,
                    _diskProvider);
            }

            if (!extension.Equals(
                    ".zip",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new NativeBackupImportException(
                    HttpStatusCode.UnsupportedMediaType,
                    "Native backup import supports .zip and .db files.");
            }

            // A compressed ZIP can expand far beyond the HTTP upload size.
            // Refuse oversized or misleading archives before extracting any
            // application-controlled temporary files.
            try
            {
                using var zip = ZipFile.OpenRead(backupPath);
                const long maxUnpackedBytes = 4000000000L;
                long unpackedBytes = 0;
                var databaseCount = 0;

                foreach (var entry in zip.Entries)
                {
                    if (entry.Length > maxUnpackedBytes - unpackedBytes)
                    {
                        throw new NativeBackupImportException(
                            HttpStatusCode.BadRequest,
                            "Backup ZIP exceeds the supported uncompressed size limit.");
                    }

                    unpackedBytes += entry.Length;
                    if (entry.Name.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
                    {
                        databaseCount++;
                    }
                }

                if (databaseCount == 0 || databaseCount > 8)
                {
                    throw new NativeBackupImportException(
                        HttpStatusCode.BadRequest,
                        "Backup ZIP must contain between one and eight SQLite databases.");
                }
            }
            catch (InvalidDataException)
            {
                throw new NativeBackupImportException(
                    HttpStatusCode.BadRequest,
                    "Backup ZIP is corrupted or is not a valid ZIP archive.");
            }

            var tempFolder =
                Path.Combine(
                    _appFolderInfo.TempFolder,
                    "native_backup_import_" +
                    Guid.NewGuid().ToString("N"));

            _diskProvider.EnsureFolder(tempFolder);

            try
            {
                ExtractDatabaseEntriesOnly(
                    backupPath,
                    tempFolder);

                var databaseCandidates =
                    Directory
                        .EnumerateFiles(
                            tempFolder,
                            "*.db",
                            SearchOption.AllDirectories)
                        .ToList();

                string databasePath = null;

                foreach (var candidate in databaseCandidates)
                {
                    try
                    {
                        using var connection =
                            OpenSourceDatabase(candidate);
                        var source =
                            DetectSource(connection);

                        if (source !=
                            NativeBackupSourceType.Unknown)
                        {
                            if (databasePath != null)
                            {
                                throw new NativeBackupImportException(
                                    HttpStatusCode.BadRequest,
                                    "The archive contains more than one recognizable application database.");
                            }

                            databasePath = candidate;
                        }
                    }
                    catch (SQLiteException)
                    {
                    }
                }

                if (databasePath == null)
                {
                    throw new NativeBackupImportException(
                        HttpStatusCode.BadRequest,
                        "Backup ZIP does not contain a recognizable Sonarr or Radarr database.");
                }

                var infoPath =
                    Directory
                        .EnumerateFiles(
                            tempFolder,
                            "INFO",
                            SearchOption.AllDirectories)
                        .FirstOrDefault();

                var sourceVersion = ReadInfoVersion(infoPath);

                return new NativeBackupPackage(
                    databasePath,
                    tempFolder,
                    sourceVersion,
                    true,
                    _diskProvider);
            }
            catch (Exception ex)
            {
                if (_diskProvider.FolderExists(tempFolder))
                {
                    _diskProvider.DeleteFolder(
                        tempFolder,
                        true);
                }

                if (ex is InvalidDataException)
                {
                    throw new NativeBackupImportException(
                        HttpStatusCode.BadRequest,
                        "Backup ZIP is corrupted or contains invalid compressed data.");
                }

                throw;
            }
        }

        // ZIPs can contain covers, config files, symlinks and paths outside
        // the backup folder. Migration only needs SQLite and bounded INFO.
        // Write flat generated filenames so archive paths are never trusted.
        private static void ExtractDatabaseEntriesOnly(
            string backupPath,
            string destination)
        {
            const long maxDatabaseBytes = 1500000000L;
            using var zip = ZipFile.OpenRead(backupPath);
            var databases = zip.Entries.Where(entry =>
                entry.Name.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
                .ToList();
            long total = 0;

            for (var index = 0; index < databases.Count; index++)
            {
                var entry = databases[index];
                if (entry.Length <= 0 ||
                    entry.Length > maxDatabaseBytes - total)
                {
                    throw new NativeBackupImportException(
                        HttpStatusCode.BadRequest,
                        "Backup ZIP SQLite data exceeds the supported extraction limit.");
                }

                CopyBackupEntry(
                    entry,
                    Path.Combine(destination, $"candidate-{index}.db"),
                    maxDatabaseBytes - total);
                total += entry.Length;
            }

            var info = zip.Entries.FirstOrDefault(entry =>
                entry.Name.Equals("INFO", StringComparison.OrdinalIgnoreCase) &&
                entry.Length > 0 && entry.Length <= 32768);
            if (info != null)
            {
                CopyBackupEntry(info, Path.Combine(destination, "INFO"), 32768);
            }
        }

        private static void CopyBackupEntry(
            ZipArchiveEntry entry,
            string destination,
            long limit)
        {
            using var input = entry.Open();
            using var output = File.Create(destination);
            var buffer = new byte[65536];
            long written = 0;
            int count;

            while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                written += count;
                if (written > limit)
                {
                    throw new NativeBackupImportException(
                        HttpStatusCode.BadRequest,
                        "Backup ZIP entry exceeded the supported extraction limit.");
                }

                output.Write(buffer, 0, count);
            }
        }

        private static SQLiteConnection OpenSourceDatabase(
            string path)
        {
            var builder =
                new SQLiteConnectionStringBuilder
                {
                    DataSource = path,
                    ReadOnly = true,
                    FailIfMissing = true
                };

            var connection =
                new SQLiteConnection(
                    builder.ConnectionString);

            connection.Open();
            return connection;
        }

        private static string ReadInfoVersion(
            string infoPath)
        {
            if (infoPath.IsNullOrWhiteSpace() ||
                !File.Exists(infoPath))
            {
                return null;
            }

            return File
                .ReadLines(infoPath)
                .Select(line => line.Trim())
                .FirstOrDefault(line =>
                    line.IsNotNullOrWhiteSpace());
        }

        private static int GetMigrationVersion(
            SQLiteConnection source)
        {
            if (!TableExists(source, "VersionInfo"))
            {
                return 0;
            }

            return source.ExecuteScalar<int?>(
                       "SELECT MAX(\"Version\") FROM \"VersionInfo\"") ??
                   0;
        }

        private static void AddSection(
            NativeBackupImportPreview preview,
            string name,
            SQLiteConnection source,
            string table)
        {
            preview.Sections.Add(
                new NativeBackupImportSection
                {
                    Name = name,
                    SourceCount =
                        TableExists(source, table)
                            ? TableCount(source, table)
                            : 0,
                    Supported = true,
                    Note = TableExists(source, table)
                        ? null
                        : "Not present in this backup."
                });
        }

        private static void AddUnsupportedSection(
            NativeBackupImportPreview preview,
            string name,
            SQLiteConnection source,
            string table,
            string note)
        {
            preview.Sections.Add(
                new NativeBackupImportSection
                {
                    Name = name,
                    SourceCount =
                        TableExists(source, table)
                            ? TableCount(source, table)
                            : 0,
                    Supported = false,
                    Note = note
                });
        }

        private static Dictionary<string, string> ReadConfig(
            SQLiteConnection source)
        {
            return source.Query(
                    "SELECT \"Key\", \"Value\" FROM \"Config\"")
                .Cast<IDictionary<string, object>>()
                .Where(row =>
                    GetObject(row, "Key") != null)
                .ToDictionary(
                    row =>
                        Convert.ToString(
                            GetObject(row, "Key"),
                            CultureInfo.InvariantCulture),
                    row =>
                        Convert.ToString(
                            GetObject(row, "Value"),
                            CultureInfo.InvariantCulture),
                    StringComparer.OrdinalIgnoreCase);
        }

        private List<NativeBackupRootPathMapping> BuildRootFolderMappings(
            SQLiteConnection source,
            IReadOnlyList<NativeBackupRootPathMapping> requestedMappings,
            NativeBackupImportPreview preview)
        {
            var roots = ReadRootFolders(source);
            var requested = requestedMappings ?? Array.Empty<NativeBackupRootPathMapping>();
            var matchedRootIds = new HashSet<int>();
            var requestedByRootId = new Dictionary<int, NativeBackupRootPathMapping>();

            foreach (var mapping in requested)
            {
                var sourceRoot = mapping.RootFolderId > 0
                    ? roots.FirstOrDefault(root => root.Id == mapping.RootFolderId)
                    : roots.FirstOrDefault(root =>
                        string.Equals(
                            NormalizePathForMatch(root.Path),
                            NormalizePathForMatch(mapping.SourcePath),
                            StringComparison.OrdinalIgnoreCase));

                if (sourceRoot == null)
                {
                    preview.BlockingReasons.Add(
                        $"Root path mapping source '{mapping.SourcePath}' is not present in the native backup.");
                    continue;
                }

                if (mapping.SourcePath.IsNotNullOrWhiteSpace() &&
                    !string.Equals(
                        NormalizePathForMatch(sourceRoot.Path),
                        NormalizePathForMatch(mapping.SourcePath),
                        StringComparison.OrdinalIgnoreCase))
                {
                    preview.BlockingReasons.Add(
                        $"Root path mapping ID {sourceRoot.Id} does not match source path '{mapping.SourcePath}'.");
                    continue;
                }

                if (!matchedRootIds.Add(sourceRoot.Id))
                {
                    preview.BlockingReasons.Add(
                        $"Native root path '{sourceRoot.Path}' has more than one target mapping.");
                    continue;
                }

                if (mapping.TargetPath.IsNullOrWhiteSpace())
                {
                    preview.BlockingReasons.Add(
                        $"Native root path '{sourceRoot.Path}' must have a target path.");
                    continue;
                }

                requestedByRootId[sourceRoot.Id] = mapping;
            }

            var result = new List<NativeBackupRootPathMapping>();

            foreach (var root in roots)
            {
                var targetPath = requestedByRootId.TryGetValue(root.Id, out var requestedMapping)
                    ? requestedMapping.TargetPath.Trim()
                    : root.Path;
                var targetExists =
                    targetPath.IsNotNullOrWhiteSpace() &&
                    _diskProvider.FolderExists(targetPath);

                result.Add(
                    new NativeBackupRootPathMapping
                    {
                        RootFolderId = root.Id,
                        SourcePath = root.Path,
                        TargetPath = targetPath,
                        TargetPathExists = targetExists
                    });

                if (!targetExists)
                {
                    preview.Warnings.Add(
                        $"Target root path '{targetPath}' for native root '{root.Path}' is not currently accessible to Media Vision. The database can still be imported without scanning media; make this path available before normal library operations.");
                }
            }

            foreach (var duplicateTarget in result
                         .Where(mapping => mapping.TargetPath.IsNotNullOrWhiteSpace())
                         .GroupBy(
                             mapping => NormalizePathForMatch(mapping.TargetPath),
                             StringComparer.OrdinalIgnoreCase)
                         .Where(group =>
                             group.Count() > 1 &&
                             group.Any(mapping =>
                                 !string.Equals(
                                     NormalizePathForMatch(mapping.SourcePath),
                                     NormalizePathForMatch(mapping.TargetPath),
                                     StringComparison.OrdinalIgnoreCase))))
            {
                preview.BlockingReasons.Add(
                    $"Multiple native root folders map to the same target path '{duplicateTarget.First().TargetPath}'. Choose a distinct target path for each root folder.");
            }

            if (result.Any(mapping =>
                    !string.Equals(
                        NormalizePathForMatch(mapping.SourcePath),
                        NormalizePathForMatch(mapping.TargetPath),
                        StringComparison.OrdinalIgnoreCase)) &&
                TableExists(source, "RemotePathMappings") &&
                TableCount(source, "RemotePathMappings") > 0)
            {
                preview.Warnings.Add(
                    "Library root remapping does not rewrite Download Client Remote Path Mapping local paths. Review those target-manager mappings after import.");
            }

            return result;
        }

        private static void ApplyRootFolderMappings(
            IDbConnection destination,
            IDbTransaction transaction,
            string table,
            IReadOnlyList<NativeBackupRootPathMapping> mappings)
        {
            if (!TableExists(destination, table))
            {
                return;
            }

            foreach (var mapping in mappings)
            {
                destination.Execute(
                    $"UPDATE {QuoteIdentifier(table)} SET \"Path\" = @TargetPath WHERE \"Id\" = @Id",
                    new
                    {
                        Id = mapping.RootFolderId,
                        TargetPath = mapping.TargetPath
                    },
                    transaction);
            }
        }

        private static void ApplySeriesPathMappings(
            SQLiteConnection source,
            IDbConnection destination,
            IDbTransaction transaction,
            IReadOnlyList<NativeBackupRootPathMapping> mappings)
        {
            if (!TableExists(source, "Series") ||
                !TableExists(destination, "Series"))
            {
                return;
            }

            var columns = GetColumns(destination, "Series")
                .Select(column => column.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var rows = ReadRows(source, "Series");

            foreach (var row in rows)
            {
                var id = GetInt(row, "Id", 0);
                var path = GetString(row, "Path", null);
                var mappedPath = MapLibraryPath(path, mappings);

                destination.Execute(
                    "UPDATE \"Series\" SET \"Path\" = @Path WHERE \"Id\" = @Id",
                    new { Id = id, Path = mappedPath },
                    transaction);

                if (columns.Contains("RootFolderPath"))
                {
                    var rootFolderPath = GetString(row, "RootFolderPath", null);
                    destination.Execute(
                        "UPDATE \"Series\" SET \"RootFolderPath\" = @RootFolderPath WHERE \"Id\" = @Id",
                        new
                        {
                            Id = id,
                            RootFolderPath = MapLibraryPath(rootFolderPath, mappings)
                        },
                        transaction);
                }
            }
        }

        private static string MapLibraryPath(
            string path,
            IReadOnlyList<NativeBackupRootPathMapping> mappings)
        {
            if (path.IsNullOrWhiteSpace() || mappings == null || mappings.Count == 0)
            {
                return path;
            }

            var normalizedPath = NormalizePathForMatch(path);
            var mapping = mappings
                .Where(candidate => candidate.SourcePath.IsNotNullOrWhiteSpace())
                .OrderByDescending(candidate => NormalizePathForMatch(candidate.SourcePath).Length)
                .FirstOrDefault(candidate =>
                    IsSameOrChildPath(
                        normalizedPath,
                        NormalizePathForMatch(candidate.SourcePath)));

            if (mapping == null)
            {
                return path;
            }

            var normalizedSource = NormalizePathForMatch(mapping.SourcePath);
            var suffix = normalizedPath.Length == normalizedSource.Length
                ? string.Empty
                : normalizedPath.Substring(normalizedSource.Length).TrimStart('/');
            var targetRoot = mapping.TargetPath?.Trim().TrimEnd('/', '\\');

            if (targetRoot.IsNullOrWhiteSpace())
            {
                return path;
            }

            if (suffix.IsNullOrWhiteSpace())
            {
                return targetRoot;
            }

            var separator = targetRoot.Contains('\\') && !targetRoot.Contains('/')
                ? '\\'
                : '/';

            return targetRoot + separator + suffix.Replace('/', separator);
        }

        private static bool IsSameOrChildPath(string path, string root)
        {
            if (path.IsNullOrWhiteSpace() || root.IsNullOrWhiteSpace())
            {
                return false;
            }

            if (string.Equals(path, root, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (root == "/")
            {
                return path.StartsWith("/", StringComparison.Ordinal);
            }

            return path.Length > root.Length &&
                   path.StartsWith(root, StringComparison.OrdinalIgnoreCase) &&
                   path[root.Length] == '/';
        }

        private static string NormalizePathForMatch(string path)
        {
            if (path.IsNullOrWhiteSpace())
            {
                return string.Empty;
            }

            var normalized = path.Trim().Replace('\\', '/');

            if (normalized == "/")
            {
                return normalized;
            }

            return normalized.TrimEnd('/');
        }

        private static List<RootFolderRow> ReadRootFolders(
            SQLiteConnection source)
        {
            if (!TableExists(source, "RootFolders"))
            {
                return new List<RootFolderRow>();
            }

            return ReadRows(source, "RootFolders")
                .Select(row =>
                    new RootFolderRow
                    {
                        Id = GetInt(row, "Id", 0),
                        Path = GetString(row, "Path", null)
                    })
                .Where(root =>
                    root.Id > 0 &&
                    root.Path.IsNotNullOrWhiteSpace())
                .ToList();
        }

        private static int FindRootFolderId(
            IReadOnlyList<RootFolderRow> roots,
            string rootPath)
        {
            if (rootPath.IsNullOrWhiteSpace())
            {
                return 0;
            }

            var normalized =
                NormalizePath(rootPath);

            return roots
                .FirstOrDefault(root =>
                    string.Equals(
                        NormalizePath(root.Path),
                        normalized,
                        StringComparison.OrdinalIgnoreCase))
                ?.Id ?? 0;
        }

        private static string NormalizePath(
            string path)
        {
            return path?
                .Trim()
                .TrimEnd('/', '\\');
        }

        private static List<IDictionary<string, object>>
            ReadRows(
                IDbConnection connection,
                string table)
        {
            if (!TableExists(connection, table))
            {
                return new List<IDictionary<string, object>>();
            }

            return connection
                .Query(
                    $"SELECT * FROM {QuoteIdentifier(table)}")
                .Cast<IDictionary<string, object>>()
                .ToList();
        }

        private static List<ColumnInfo> GetColumns(
            IDbConnection connection,
            string table)
        {
            return connection
                .Query(
                    $"PRAGMA table_info({QuoteIdentifier(table)})")
                .Cast<IDictionary<string, object>>()
                .Select(row =>
                    new ColumnInfo
                    {
                        Name =
                            Convert.ToString(
                                GetObject(row, "name"),
                                CultureInfo.InvariantCulture),
                        NotNull =
                            Convert.ToInt32(
                                GetObject(row, "notnull") ?? 0,
                                CultureInfo.InvariantCulture) != 0,
                        DefaultValue =
                            GetObject(row, "dflt_value"),
                        PrimaryKey =
                            Convert.ToInt32(
                                GetObject(row, "pk") ?? 0,
                                CultureInfo.InvariantCulture) != 0
                    })
                .ToList();
        }

        private static bool TableExists(
            IDbConnection connection,
            string table)
        {
            return connection.ExecuteScalar<int>(
                       "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND lower(name)=lower(@Table)",
                       new { Table = table }) >
                   0;
        }

        private static int TableCount(
            IDbConnection connection,
            string table)
        {
            return connection.ExecuteScalar<int>(
                $"SELECT COUNT(*) FROM {QuoteIdentifier(table)}");
        }

        private static void ClearTable(
            IDbConnection destination,
            IDbTransaction transaction,
            string table)
        {
            if (TableExists(destination, table))
            {
                destination.Execute(
                    $"DELETE FROM {QuoteIdentifier(table)}",
                    transaction: transaction);
            }
        }

        private static string QuoteIdentifier(
            string identifier)
        {
            return "\"" +
                   identifier.Replace("\"", "\"\"") +
                   "\"";
        }

        private static object GetObject(
            IDictionary<string, object> row,
            string key)
        {
            var pair = row.FirstOrDefault(item =>
                item.Key.Equals(
                    key,
                    StringComparison.OrdinalIgnoreCase));

            return pair.Key == null ||
                   pair.Value == DBNull.Value
                ? null
                : pair.Value;
        }

        private static string GetString(
            IDictionary<string, object> row,
            string key,
            string defaultValue)
        {
            var value = GetObject(row, key);

            return value == null
                ? defaultValue
                : Convert.ToString(
                    value,
                    CultureInfo.InvariantCulture);
        }

        private static int GetInt(
            IDictionary<string, object> row,
            string key,
            int defaultValue)
        {
            var value = GetObject(row, key);

            if (value == null)
            {
                return defaultValue;
            }

            return int.TryParse(
                Convert.ToString(
                    value,
                    CultureInfo.InvariantCulture),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var parsed)
                ? parsed
                : defaultValue;
        }

        private static bool GetBool(
            IDictionary<string, object> row,
            string key,
            bool defaultValue)
        {
            var value = GetObject(row, key);

            if (value == null)
            {
                return defaultValue;
            }

            if (value is bool boolValue)
            {
                return boolValue;
            }

            var text =
                Convert.ToString(
                    value,
                    CultureInfo.InvariantCulture);

            if (bool.TryParse(text, out var parsedBool))
            {
                return parsedBool;
            }

            return int.TryParse(
                       text,
                       NumberStyles.Integer,
                       CultureInfo.InvariantCulture,
                       out var parsedInt)
                ? parsedInt != 0
                : defaultValue;
        }

        private static int GetInt(
            IReadOnlyDictionary<string, string> config,
            string key,
            int defaultValue)
        {
            return config.TryGetValue(key, out var value) &&
                   int.TryParse(
                       value,
                       NumberStyles.Integer,
                       CultureInfo.InvariantCulture,
                       out var parsed)
                ? parsed
                : defaultValue;
        }

        private static bool GetBool(
            IReadOnlyDictionary<string, string> config,
            string key,
            bool defaultValue)
        {
            if (!config.TryGetValue(key, out var value))
            {
                return defaultValue;
            }

            if (bool.TryParse(value, out var parsedBool))
            {
                return parsedBool;
            }

            return int.TryParse(
                       value,
                       NumberStyles.Integer,
                       CultureInfo.InvariantCulture,
                       out var parsedInt)
                ? parsedInt != 0
                : defaultValue;
        }

        private static string GetString(
            IReadOnlyDictionary<string, string> config,
            string key,
            string defaultValue)
        {
            return config.TryGetValue(key, out var value)
                ? value
                : defaultValue;
        }

        private static int GetEnumValue(
            IReadOnlyDictionary<string, string> config,
            string key,
            IReadOnlyDictionary<string, int> mappings,
            int defaultValue)
        {
            if (!config.TryGetValue(key, out var value))
            {
                return defaultValue;
            }

            if (int.TryParse(
                    value,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out var numeric))
            {
                return numeric;
            }

            return mappings.TryGetValue(value, out var mapped)
                ? mapped
                : defaultValue;
        }

        private static string NormalizeImdbId(
            string imdbId)
        {
            return Parser.Parser.NormalizeImdbId(
                imdbId?
                    .Trim()
                    .ToLowerInvariant());
        }

        private sealed class NativeBackupPackage :
            IDisposable
        {
            private readonly bool _deleteTempFolder;
            private readonly IDiskProvider _diskProvider;

            public NativeBackupPackage(
                string databasePath,
                string tempFolder,
                string sourceVersion,
                bool deleteTempFolder,
                IDiskProvider diskProvider)
            {
                DatabasePath = databasePath;
                TempFolder = tempFolder;
                SourceVersion = sourceVersion;
                _deleteTempFolder = deleteTempFolder;
                _diskProvider = diskProvider;
            }

            public string DatabasePath { get; }
            public string TempFolder { get; }
            public string SourceVersion { get; }

            public void Dispose()
            {
                SQLiteConnection.ClearAllPools();

                if (_deleteTempFolder &&
                    TempFolder.IsNotNullOrWhiteSpace() &&
                    _diskProvider.FolderExists(TempFolder))
                {
                    _diskProvider.DeleteFolder(
                        TempFolder,
                        true);
                }
            }
        }

        private sealed class TableCopySpec
        {
            public TableCopySpec(
                string sourceTable,
                string destinationTable,
                bool requiredForLibrary = false)
            {
                SourceTable = sourceTable;
                DestinationTable = destinationTable;
                RequiredForLibrary = requiredForLibrary;
            }

            public string SourceTable { get; }
            public string DestinationTable { get; }
            public bool RequiredForLibrary { get; }
        }

        private sealed class ColumnInfo
        {
            public string Name { get; set; }
            public bool NotNull { get; set; }
            public object DefaultValue { get; set; }
            public bool PrimaryKey { get; set; }
        }

        private sealed class RootFolderRow
        {
            public int Id { get; set; }
            public string Path { get; set; }
        }

        private sealed class ImportedMovieIdentity
        {
            public string ImdbId { get; set; }
            public int TmdbId { get; set; }
            public string Title { get; set; }
            public int Year { get; set; }
        }
    }
}
