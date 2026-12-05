#pragma warning disable SA1117
using System.Security.Cryptography;
using System.Text.Json;
using MediaVision.Common.Crypto;
using MediaVision.Common.Disk;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using MediaVision.Core.Backup;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V5.System.Backup;

[V5ApiController("system/backup")]
public class BackupController : Controller
{
    private readonly IBackupService _backupService;
    private readonly INativeBackupImportService _nativeBackupImportService;
    private readonly IAppFolderInfo _appFolderInfo;
    private readonly IDiskProvider _diskProvider;
    private readonly ICommandRepository? _commands;

    private static readonly List<string> ValidExtensions = new() { ".zip", ".db" };
    private static readonly List<string> NativeImportExtensions = new() { ".zip", ".db" };

    public BackupController(IBackupService backupService,
                            INativeBackupImportService nativeBackupImportService,
                            IAppFolderInfo appFolderInfo,
                            IDiskProvider diskProvider,
                            ICommandRepository? commands = null)
    {
        _backupService = backupService;
        _nativeBackupImportService = nativeBackupImportService;
        _appFolderInfo = appFolderInfo;
        _diskProvider = diskProvider;
        _commands = commands;
    }

    [HttpGet("components")]
    [Produces("application/json")]
    public IActionResult Components()
    {
        try
        {
            return Ok(BackupComponentInventory.Scan(
                _appFolderInfo.GetAppDataPath(), _appFolderInfo.GetConfigPath()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                   or OverflowException or ArgumentException)
        {
            return StatusCode(503, new
            {
                error = "Component sizes unavailable; check local filesystem access."
            });
        }
    }

    [HttpGet("progress")]
    [Produces("application/json")]
    public object Progress() => BackupProgressTracker.Snapshot();

    [HttpGet]
    [Produces("application/json")]
    public Ok<List<BackupResource>> GetAll()
    {
        var backups = _backupService.GetBackups();

        var resources = backups.Select(backup => new BackupResource
            {
                Id = GetBackupId(backup),
                Name = backup.Name,
                Path = $"/backup/{backup.Type.ToString().ToLowerInvariant()}/{backup.Name}",
                Size = backup.Size,
                Type = backup.Type,
                Time = backup.Time
            })
            .OrderByDescending(b => b.Time)
            .ToList();

        return TypedResults.Ok(resources);
    }

    // Only backups created by Media Vision in its managed backup directories.
    // Imported legacy Sonarr/NZBDrone archives and unrelated ZIP files are
    // deliberately NOT targets of this bulk operation.
    private static bool IsManagedMediaVisionBackup(string name)
    {
        return name.StartsWith("media-vision_backup_v", StringComparison.OrdinalIgnoreCase) &&
               name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
               Path.GetFileName(name) == name &&
               name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }

    [HttpDelete("all")]
    [Produces("application/json")]
    public ActionResult<object> DeleteAll(
        [FromQuery] int expectedCount,
        [FromQuery] long expectedSize,
        [FromQuery] string? confirmation = null)
    {
        if (confirmation != "REMOVE ALL BACKUPS")
        {
            return BadRequest("Explicit Remove All Backups confirmation required.");
        }

        if (_commands == null ||
            _commands.All().Any(command =>
                command.Name == "Backup" &&
                (command.Status == CommandStatus.Started ||
                 command.Status == CommandStatus.Queued)))
        {
            return Conflict("Cannot clear backups while a backup is active.");
        }

        if (expectedCount <= 0 || expectedSize < 0)
        {
            return BadRequest("Preview the Media Vision backup list before clearing.");
        }

        if (!global::System.Threading.Monitor.TryEnter(BackupOperationGate.Sync))
        {
            return Conflict("Backup, restore or import is already running.");
        }

        try
        {
        var targets = _backupService.GetBackups()
            .Where(item => IsManagedMediaVisionBackup(item.Name))
            .ToList();
        if (targets.Count != expectedCount || targets.Sum(item => item.Size) != expectedSize)
        {
            return Conflict("The backup list changed. Refresh and confirm again.");
        }

        var deleted = 0;
        long reclaimed = 0;
        var failures = new List<string>();

        foreach (var item in targets)
        {
            try
            {
                var directory = Path.GetFullPath(_backupService.GetBackupFolder(item.Type));
                var path = Path.GetFullPath(Path.Combine(directory, item.Name));
                var managedRoot = Path.GetFullPath(_backupService.GetBackupFolder());
                var root = Path.GetFullPath(managedRoot + Path.DirectorySeparatorChar);
                if (!directory.StartsWith(root, StringComparison.Ordinal) ||
                    !string.Equals(
                        Path.GetDirectoryName(path),
                        directory,
                        StringComparison.Ordinal) ||
                    new DirectoryInfo(managedRoot).LinkTarget != null ||
                    new DirectoryInfo(directory).LinkTarget != null ||
                    new FileInfo(path).LinkTarget != null ||
                    !_diskProvider.FileExists(path) ||
                    _diskProvider.GetFileSize(path) != item.Size)
                {
                    failures.Add(item.Name + ": ownership, path or size changed");
                    continue;
                }

                _diskProvider.DeleteFile(path);
                if (_diskProvider.FileExists(path))
                {
                    failures.Add(item.Name + ": deletion could not be verified");
                    continue;
                }

                deleted++;
                reclaimed += item.Size;
                NLog.LogManager.GetCurrentClassLogger().Info(
                    "Deleted owned Media Vision backup {0} ({1} bytes)", item.Name, item.Size);
            }
            catch (Exception)
            {
                // Don't expose raw paths or sensitive filesystem exceptions.
                failures.Add(item.Name + ": deletion failed");
            }
        }

        return Ok(new
        {
            deletedCount = deleted,
            reclaimedBytes = reclaimed,
            failedCount = failures.Count,
            failures
        });
        }
        finally
        {
            global::System.Threading.Monitor.Exit(BackupOperationGate.Sync);
        }
    }

    [RestDeleteById]
    public Results<NoContent, NotFound> Delete(int id)
    {
        var backup = GetBackupById(id);

        if (backup == null)
        {
            throw new NotFoundException();
        }

        var path = GetBackupPath(backup);

        if (!_diskProvider.FileExists(path))
        {
            throw new NotFoundException();
        }

        _diskProvider.DeleteFile(path);

        return TypedResults.NoContent();
    }

    [HttpPost("restore/{id:int}")]
    [Produces("application/json")]
    public Results<Ok<BackupRestoreResource>, NotFound> Restore([FromRoute] int id)
    {
        var backup = GetBackupById(id);

        if (backup == null)
        {
            return TypedResults.NotFound();
        }

        var path = GetBackupPath(backup);
        _backupService.Restore(path);

        return TypedResults.Ok(new BackupRestoreResource
        {
            RestartRequired = true
        });
    }

    [HttpPost("restore/upload")]
    [Produces("application/json")]
    [RequestFormLimits(MultipartBodyLengthLimit = 5000000000)]
    public Results<Ok<BackupRestoreResource>, BadRequest<BackupRestoreErrorResource>> RestoreUpload()
    {
        var files = Request.Form.Files;

        if (files.Count == 0)
        {
            throw new BadRequestException("file must be provided");
        }

        var file = files[0];
        var extension = Path.GetExtension(file.FileName);

        if (!ValidExtensions.Contains(extension))
        {
            return TypedResults.BadRequest(new BackupRestoreErrorResource
            {
                Error = $"Invalid extension, must be one of: {string.Join(", ", ValidExtensions)}"
            });
        }

        var path = Path.Combine(_appFolderInfo.TempFolder, $"media-vision_backup_restore{extension}");

        try
        {
            _diskProvider.SaveStream(file.OpenReadStream(), path);
            _backupService.Restore(path);

            return TypedResults.Ok(new BackupRestoreResource
            {
                RestartRequired = true
            });
        }
        finally
        {
            if (_diskProvider.FileExists(path))
            {
                _diskProvider.DeleteFile(path);
            }
        }
    }

    [HttpPost("native/preview")]
    [Produces("application/json")]
    [RequestFormLimits(MultipartBodyLengthLimit = 1500000000)]
    public Ok<NativeBackupImportPreviewResource> PreviewNativeBackup()
    {
        return TypedResults.Ok(WithNativeBackupUpload((path, mappings) =>
        {
            var preview = _nativeBackupImportService.Preview(path, mappings, ParseImportOptions());
            ValidateSourceManager(preview);
            var resource = ToResource(preview);
            resource.SourceSha256 = ComputeSha256(path);
            return resource;
        }));
    }

    // The upload is accepted as a tracked, explicitly confirmed job. Import
    // proceeds after the HTTP request returns; polling is safe if the browser
    // disconnects or its request times out. Restart never auto-retries a job.
    [HttpPost("native/start")]
    [RequestFormLimits(MultipartBodyLengthLimit = 1500000000)]
    public IActionResult StartNativeImport()
    {
        return WithNativeBackupUpload<IActionResult>((path, mappings) =>
        {
            var preview = ValidateConfirmedNativeImport(path, mappings);
            var sha = ComputeSha256(path);
            var options = ParseImportOptions();
            var requestId = Request.Form["requestId"].ToString();
            var identitiesReviewed = Request.Form["identityReviewed"].ToString() == "true";

            var fingerprint = Convert.ToHexString(SHA256.HashData(
                global::System.Text.Encoding.UTF8.GetBytes(
                    JsonSerializer.Serialize(new
                    {
                        Sha = sha,
                        Source = preview.Source.ToString(),
                        Options = options,
                        Mappings = mappings
                    })))).ToLowerInvariant();

            var appData = _appFolderInfo.GetAppDataPath();
            try
            {
                var receipt = NativeImportJobStore.Start(
                    appData, requestId, fingerprint, preview.Source.ToString(),
                    preview.Target.ToString(), path, (staged, jobId) =>
                    {
                        NativeImportJobStore.Report(appData, jobId, "running", "Rechecking native identities", 10);
                        var fresh = _nativeBackupImportService.Preview(staged, mappings, options);
                        if (fresh.Source != preview.Source ||
                            fresh.Target != preview.Target || !fresh.CanImport ||
                            (!options.IsSelectiveImport && fresh.IdentitySummary.ReviewCount > 0 &&
                             !identitiesReviewed))
                        {
                            throw new BadRequestException(
                                "Source identities or destination state changed. Preview again.");
                        }

                        using (NativeImportProgressContext.Subscribe((phase, percent) =>
                            NativeImportJobStore.Report(appData, jobId, "running", phase, percent)))
                        {
                            return ToResource(_nativeBackupImportService.Import(staged, mappings, options));
                        }
                    });
                return Accepted($"/api/v5/system/backup/native/job/{receipt.JobId}", receipt);
            }
            catch (ArgumentException e)
            {
                return BadRequest(e.Message);
            }
            catch (InvalidOperationException e)
            {
                return Conflict(e.Message);
            }
        });
    }

    [HttpGet("native/job/{jobId}")]
    public IActionResult NativeImportJob([FromRoute] string jobId)
    {
        if (!Guid.TryParseExact(jobId, "N", out var verifiedId))
        {
            return NotFound();
        }

        var job = NativeImportJobStore.Get(_appFolderInfo.GetAppDataPath(), verifiedId);
        return job == null ? NotFound() : Ok(job);
    }

    [HttpGet("native/latest")]
    public IActionResult LatestNativeImport([FromQuery] string sourceManager)
    {
        if (sourceManager is not ("Sonarr" or "Radarr"))
        {
            return BadRequest("Select Sonarr or Radarr.");
        }

        var job = NativeImportJobStore.Latest(_appFolderInfo.GetAppDataPath(), sourceManager);
        return job == null ? NotFound() : Ok(job);
    }

    private NativeBackupImportPreview ValidateConfirmedNativeImport(
        string path, IReadOnlyList<NativeBackupRootPathMapping> mappings)
    {
        if (Request.Form["confirmed"].ToString() != "true")
        {
            throw new BadRequestException("Explicit confirmation is required before database import.");
        }

        var expected = Request.Form["sourceSha256"].ToString();
        if (expected.Length != 64 ||
            !string.Equals(expected, ComputeSha256(path), StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException("The uploaded database differs from the previewed file.");
        }

        var options = ParseImportOptions();
        if (options.OverwriteTarget == options.IsSelectiveImport)
        {
            throw new BadRequestException("Choose explicit manager replacement or selected settings only.");
        }

        var preview = _nativeBackupImportService.Preview(path, mappings, options);
        ValidateSourceManager(preview);
        var required = options.IsSelectiveImport
            ? (preview.Target == NativeBackupTargetManager.Series
                ? "IMPORT SERIES SETTINGS" : "IMPORT MOVIES SETTINGS")
            : (preview.Target == NativeBackupTargetManager.Series
                ? "OVERWRITE SERIES" : "OVERWRITE MOVIES");
        if (!string.Equals(Request.Form["overwriteConfirmation"].ToString(), required,
                StringComparison.Ordinal))
        {
            throw new BadRequestException($"Type {required} to confirm.");
        }

        if (!preview.CanImport)
        {
            throw new BadRequestException(
                "Target manager is not ready: " + string.Join(" ", preview.BlockingReasons));
        }

        if (!options.IsSelectiveImport &&
            preview.IdentitySummary.ReviewCount > 0 &&
            Request.Form["identityReviewed"].ToString() != "true")
        {
            throw new BadRequestException("Explicitly review and acknowledge flagged source identities.");
        }

        return preview;
    }

    [HttpPost("native/import")]
    [Produces("application/json")]
    [RequestFormLimits(MultipartBodyLengthLimit = 1500000000)]
    public Ok<NativeBackupImportResultResource> ImportNativeBackup()
    {
        return TypedResults.Ok(WithNativeBackupUpload((path, mappings) =>
        {
            if (Request.Form["confirmed"].ToString() != "true")
            {
                throw new BadRequestException("Explicit confirmation is required before database import.");
            }

            var expectedSha = Request.Form["sourceSha256"].ToString();
            if (expectedSha.Length != 64 ||
                !string.Equals(expectedSha, ComputeSha256(path), StringComparison.OrdinalIgnoreCase))
            {
                throw new BadRequestException("The uploaded database differs from the previewed file. Preview it again.");
            }

            var options = ParseImportOptions();
            if (options.OverwriteTarget == options.IsSelectiveImport)
            {
                throw new BadRequestException(
                    "Choose either explicit manager replacement or selected settings only.");
            }

            var preview = _nativeBackupImportService.Preview(path, mappings, options);
            ValidateSourceManager(preview);

            var requiredConfirmation = options.IsSelectiveImport
                ? (preview.Target == NativeBackupTargetManager.Series
                    ? "IMPORT SERIES SETTINGS"
                    : "IMPORT MOVIES SETTINGS")
                : (preview.Target == NativeBackupTargetManager.Series
                    ? "OVERWRITE SERIES"
                    : "OVERWRITE MOVIES");
            if (!string.Equals(
                Request.Form["overwriteConfirmation"].ToString(),
                requiredConfirmation,
                StringComparison.Ordinal))
            {
                throw new BadRequestException(
                    $"Type {requiredConfirmation} to confirm selected-manager replacement.");
            }

            if (!preview.CanImport)
            {
                throw new BadRequestException(
                    "The target manager is not ready for migration: " +
                    string.Join(" ", preview.BlockingReasons));
            }

            if (!options.IsSelectiveImport &&
                preview.IdentitySummary.ReviewCount > 0 &&
                Request.Form["identityReviewed"].ToString() != "true")
            {
                throw new BadRequestException(
                    "Review the flagged source identities and explicitly acknowledge the review before replacement.");
            }

            return ToResource(_nativeBackupImportService.Import(path, mappings, options));
        }));
    }

    private void ValidateSourceManager(NativeBackupImportPreview preview)
    {
        var expected = Request.Form["sourceManager"].ToString();
        if ((expected != "Sonarr" && expected != "Radarr") ||
            !string.Equals(expected, preview.Source.ToString(), StringComparison.Ordinal))
        {
            throw new BadRequestException("Source database does not match the selected Series or Movies manager.");
        }
    }

    private NativeBackupImportOptions ParseImportOptions()
    {
        return new NativeBackupImportOptions
        {
            IncludeProviders = Request.Form["includeProviders"].ToString() == "true",
            IncludeConfiguration = Request.Form["includeConfiguration"].ToString() == "true",
            IncludeTags = Request.Form["includeTags"].ToString() == "true",
            OverwriteTarget = Request.Form["overwriteTarget"].ToString() == "true",
            SelectOverviewFilters = Request.Form["selectOverviewFilters"].ToString() == "true",
            SelectReleaseProfiles = Request.Form["selectReleaseProfiles"].ToString() == "true",
            SelectTagDefinitions = Request.Form["selectTagDefinitions"].ToString() == "true",
            SelectDelayProfiles = Request.Form["selectDelayProfiles"].ToString() == "true"
        };
    }

    private static string ComputeSha256(string path)
    {
        using var source = global::System.IO.File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant();
    }

    private T WithNativeBackupUpload<T>(Func<string, IReadOnlyList<NativeBackupRootPathMapping>, T> action)
    {
        var files = Request.Form.Files;

        if (files.Count == 0)
        {
            throw new BadRequestException("file must be provided");
        }

        var file = files[0];
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (!NativeImportExtensions.Contains(extension))
        {
            throw new UnsupportedMediaTypeException(
                $"Invalid extension, must be one of: {string.Join(", ", NativeImportExtensions)}");
        }

        var path = Path.Combine(
            _appFolderInfo.TempFolder,
            $"media_vision_native_backup_{Guid.NewGuid():N}{extension}");

        try
        {
            _diskProvider.SaveStream(file.OpenReadStream(), path);
            return action(path, ParseRootPathMappings());
        }
        finally
        {
            if (_diskProvider.FileExists(path))
            {
                _diskProvider.DeleteFile(path);
            }
        }
    }

    private IReadOnlyList<NativeBackupRootPathMapping> ParseRootPathMappings()
    {
        var json = Request.Form["rootPathMappings"].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(json))
        {
            return Array.Empty<NativeBackupRootPathMapping>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<NativeBackupRootPathMapping>>(
                       json,
                       new JsonSerializerOptions
                       {
                           PropertyNameCaseInsensitive = true
                       }) ??
                   new List<NativeBackupRootPathMapping>();
        }
        catch (JsonException ex)
        {
            throw new BadRequestException(
                $"rootPathMappings must be a valid JSON array: {ex.Message}");
        }
    }

    private static NativeBackupImportPreviewResource ToResource(
        NativeBackupImportPreview preview)
    {
        return new NativeBackupImportPreviewResource
        {
            Source = preview.Source.ToString(),
            Target = preview.Target.ToString(),
            SourceVersion = preview.SourceVersion,
            SourceMigrationVersion = preview.SourceMigrationVersion,
            SourceDatabaseHealthy = preview.SourceDatabaseHealthy,
            CanImport = preview.CanImport,
            SkippedItems = preview.SkippedItems,
            IdentitySummary = new NativeBackupIdentitySummaryResource
            {
                Total = preview.IdentitySummary.Total,
                ImdbPresent = preview.IdentitySummary.ImdbPresent,
                ImdbMissing = preview.IdentitySummary.ImdbMissing,
                ImdbInvalid = preview.IdentitySummary.ImdbInvalid,
                DuplicateImdb = preview.IdentitySummary.DuplicateImdb,
                DuplicateProvider = preview.IdentitySummary.DuplicateProvider,
                FolderYearConflict = preview.IdentitySummary.FolderYearConflict,
                FolderYearWarnings = preview.IdentitySummary.FolderYearWarnings
                    .Select(item => new NativeBackupFolderYearWarningResource
                    {
                        Title = item.Title,
                        ProviderId = item.ProviderId,
                        FolderYear = item.FolderYear,
                        MetadataYear = item.MetadataYear
                    }).ToList(),
                ReviewCount = preview.IdentitySummary.ReviewCount,
                ReviewItems = preview.IdentitySummary.ReviewItems.Select(item =>
                    new NativeBackupIdentityReviewItemResource
                    {
                        Title = item.Title,
                        ImdbId = item.ImdbId,
                        ProviderId = item.ProviderId,
                        Reason = item.Reason
                    }).ToList()
            },
            OverwriteTarget = preview.OverwriteTarget,
            ExistingTargetRecords = preview.ExistingTargetRecords,
            Sections = preview.Sections.Select(section =>
                new NativeBackupImportSectionResource
                {
                    Name = section.Name,
                    SourceCount = section.SourceCount,
                    Supported = section.Supported,
                    Note = section.Note
                }).ToList(),
            RootFolders = preview.RootFolders.Select(mapping =>
                new NativeBackupRootPathMappingResource
                {
                    RootFolderId = mapping.RootFolderId,
                    SourcePath = mapping.SourcePath,
                    TargetPath = mapping.TargetPath,
                    TargetPathExists = mapping.TargetPathExists
                }).ToList(),
            Warnings = preview.Warnings.ToList(),
            BlockingReasons = preview.BlockingReasons.ToList()
        };
    }

    private static NativeBackupImportResultResource ToResource(
        NativeBackupImportResult result)
    {
        return new NativeBackupImportResultResource
        {
            Source = result.Source.ToString(),
            Target = result.Target.ToString(),
            RestartRequired = result.RestartRequired,
            ImportedItems = result.ImportedItems,
            SkippedItems = result.SkippedItems,
            Warnings = result.Warnings.ToList()
        };
    }

    private string GetBackupPath(MediaVision.Core.Backup.Backup backup)
    {
        return Path.Combine(_backupService.GetBackupFolder(backup.Type), backup.Name);
    }

    private static int GetBackupId(MediaVision.Core.Backup.Backup backup)
    {
        return HashConverter.GetHashInt31($"backup-{backup.Type}-{backup.Name}");
    }

    private MediaVision.Core.Backup.Backup? GetBackupById(int id)
    {
        return _backupService.GetBackups().SingleOrDefault(b => GetBackupId(b) == id);
    }
}
