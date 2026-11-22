using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MediaVision.Common.Crypto;
using MediaVision.Common.Disk;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using MediaVision.Core.Backup;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.System.Backup
{
    [V3ApiController("system/backup")]
    public class BackupController : Controller
    {
        private readonly IBackupService _backupService;
        private readonly INativeBackupImportService _nativeBackupImportService;
        private readonly IAppFolderInfo _appFolderInfo;
        private readonly IDiskProvider _diskProvider;

        private static readonly List<string> ValidExtensions = new() { ".zip", ".db" };
        private static readonly List<string> NativeImportExtensions = new() { ".zip", ".db" };

        public BackupController(IBackupService backupService,
                            INativeBackupImportService nativeBackupImportService,
                            IAppFolderInfo appFolderInfo,
                            IDiskProvider diskProvider)
        {
            _backupService = backupService;
            _nativeBackupImportService = nativeBackupImportService;
            _appFolderInfo = appFolderInfo;
            _diskProvider = diskProvider;
        }

        [HttpGet]
        public List<BackupResource> GetBackupFiles()
        {
            var backups = _backupService.GetBackups();

            return backups.Select(b => new BackupResource
                {
                    Id = GetBackupId(b),
                    Name = b.Name,
                    Path = $"/backup/{b.Type.ToString().ToLower()}/{b.Name}",
                    Size = b.Size,
                    Type = b.Type,
                    Time = b.Time
                })
                .OrderByDescending(b => b.Time)
                .ToList();
        }

        [RestDeleteById]
        public object DeleteBackup(int id)
        {
            var backup = GetBackup(id);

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

            return new { };
        }

        [HttpPost("restore/{id:int}")]
        public object Restore([FromRoute] int id)
        {
            var backup = GetBackup(id);

            if (backup == null)
            {
                throw new NotFoundException();
            }

            var path = GetBackupPath(backup);

            _backupService.Restore(path);

            return new
            {
                RestartRequired = true
            };
        }

        [HttpPost("restore/upload")]
        [RequestFormLimits(MultipartBodyLengthLimit = 5000000000)]
        public object UploadAndRestore()
        {
            var files = Request.Form.Files;

            if (files.Empty())
            {
                throw new BadRequestException("file must be provided");
            }

            var file = files[0];
            var extension = Path.GetExtension(file.FileName);

            if (!ValidExtensions.Contains(extension))
            {
                throw new UnsupportedMediaTypeException($"Invalid extension, must be one of: {ValidExtensions.Join(", ")}");
            }

            var path = Path.Combine(_appFolderInfo.TempFolder, $"media-vision_backup_restore{extension}");

            try
            {
                _diskProvider.SaveStream(file.OpenReadStream(), path);
                _backupService.Restore(path);

                return new
                {
                    RestartRequired = true
                };
            }
            finally
            {
                if (_diskProvider.FileExists(path))
                {
                    _diskProvider.DeleteFile(path);
                }
            }
        }

        [NonAction] // Historical native configuration import, intentionally excluded from the API.
        [RequestFormLimits(MultipartBodyLengthLimit = 5000000000)]
        public NativeBackupImportPreviewResource PreviewNativeBackup()
        {
            return WithNativeBackupUpload((path, mappings) =>
                ToResource(_nativeBackupImportService.Preview(path, mappings)));
        }

        [NonAction] // Historical native configuration import, intentionally excluded from the API.
        [RequestFormLimits(MultipartBodyLengthLimit = 5000000000)]
        public NativeBackupImportResultResource ImportNativeBackup()
        {
            return WithNativeBackupUpload((path, mappings) =>
                ToResource(_nativeBackupImportService.Import(path, mappings)));
        }

        private T WithNativeBackupUpload<T>(Func<string, IReadOnlyList<NativeBackupRootPathMapping>, T> action)
        {
            var files = Request.Form.Files;

            if (files.Empty())
            {
                throw new BadRequestException("file must be provided");
            }

            var file = files[0];
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

            if (!NativeImportExtensions.Contains(extension))
            {
                throw new UnsupportedMediaTypeException(
                    $"Invalid extension, must be one of: {NativeImportExtensions.Join(", ")}");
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

        private int GetBackupId(MediaVision.Core.Backup.Backup backup)
        {
            return HashConverter.GetHashInt31($"backup-{backup.Type}-{backup.Name}");
        }

        private MediaVision.Core.Backup.Backup GetBackup(int id)
        {
            return _backupService.GetBackups().SingleOrDefault(b => GetBackupId(b) == id);
        }
    }
}
