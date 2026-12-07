#pragma warning disable SA1117, SA1503, SA1513, SA1501, SA1519, SA1408, CA1849, CA2016, CA3003, IDE0005
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using MediaVision.Core.Backup;
using MediaVision.Core.Configuration;
using MediaVision.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V5.System.Backup;

[V5ApiController("system/backup/bundle")]
public sealed class ComponentRecoveryController : Controller
{
    private const long MaxUpload = 36L * 1024 * 1024 * 1024;
    private readonly IBackupService _backup;
    private readonly IConfigService _config;
    private readonly IAppFolderInfo _app;

    public ComponentRecoveryController(IBackupService backup,
        IConfigService config, IAppFolderInfo app)
    {
        _backup = backup;
        _config = config;
        _app = app;
    }

    [HttpPost("create")]
    public IActionResult Create([FromBody] RecoverySelection? selection)
    {
        try
        {
            if (selection is null) return BadRequest(new { error = "Select components." });
            return Accepted("", ComponentRecoveryCoordinator.StartBackup(
                _app.GetAppDataPath(), _backup, selection).Snapshot());
        }
        catch (ArgumentException) { return BadRequest(new { error = "Invalid component selection." }); }
        catch (InvalidOperationException) { return Conflict(new { error = "Recovery already in progress." }); }
    }

    [HttpPost("export")]
    public IActionResult ExportToBrowser([FromBody] RecoverySelection? selection)
    {
        try
        {
            if (selection is null)
            {
                return BadRequest(new { error = "Select Media Vision components." });
            }
            return Accepted("", ComponentRecoveryCoordinator.StartExport(
                _app.GetAppDataPath(), _backup, selection).Snapshot());
        }
        catch (ArgumentException)
        {
            return BadRequest(new { error = "Only Media Vision Core components can be exported." });
        }
        catch (InvalidOperationException)
        {
            return Conflict(new { error = "Another recovery operation is running." });
        }
        catch (IOException)
        {
            return StatusCode(507, new
            {
                error = "Insufficient space for a consistent Core database snapshot. " +
                    "Browser export avoids storing the final ZIP but still needs snapshot space."
            });
        }
    }

    [HttpPost("prepare")]
    public IActionResult Prepare()
    {
        try
        {
            return Accepted("", ComponentRecoveryCoordinator.PrepareUpload(
                _app.GetAppDataPath()).Snapshot());
        }
        catch (InvalidOperationException)
        {
            return Conflict(new { error = "Another component recovery is running." });
        }
    }

    [HttpPost("{id}/upload")]
    [RequestSizeLimit(MaxUpload)]
    public async Task<IActionResult> Upload(string id)
    {
        var job = ComponentRecoveryCoordinator.Get(id);
        if (job is null) return NotFound();
        if (Request.ContentType?.Split(';')[0].Trim() != "application/zip" ||
            Request.ContentLength is not long size || size is < 100 or > MaxUpload)
            return BadRequest(new { error = "Choose a supported ZIP bundle." });
        var limits = HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (limits is { IsReadOnly: false }) limits.MaxRequestBodySize = MaxUpload;
        try
        {
            await ComponentRecoveryCoordinator.Upload(job,
                Request.Body, size, HttpContext.RequestAborted);
            return Ok(job.Snapshot());
        }
        catch (ArgumentException) { return BadRequest(new { error = "Unsupported recovery archive." }); }
        catch (Exception ex) when (ex is InvalidDataException or IOException
                                   or InvalidOperationException or global::System.Text.Json.JsonException)
        {
            return BadRequest(new { error = "Recovery archive failed validation or is already in progress." });
        }
    }

    [HttpPost("{id}/restore")]
    public IActionResult Restore(string id, [FromBody] RecoverySelection? selection)
    {
        var job = ComponentRecoveryCoordinator.Get(id);
        if (job is null) return NotFound();
        try
        {
            if (selection is null) return BadRequest(new { error = "Select recovery components." });
            return Accepted("", ComponentRecoveryCoordinator.StartRestore(
                job, _backup, _config, selection,
                _app.GetAppDataPath()).Snapshot());
        }
        catch (ArgumentException) { return BadRequest(new { error = "Selection not present in the verified bundle." }); }
        catch (InvalidOperationException) { return Conflict(new { error = "Component restoration unavailable." }); }
    }

    [HttpGet("{id}")]
    public IActionResult Status(string id)
    {
        var job = ComponentRecoveryCoordinator.Get(id);
        return job is null ? NotFound() : Ok(job.Snapshot());
    }

    [HttpGet("{id}/download")]
    public async Task<IActionResult> Download(string id)
    {
        var job = ComponentRecoveryCoordinator.Get(id);
        if (job is null || job.Kind != "backup" ||
            job.State != "completed" || job.BundlePath is null ||
            !global::System.IO.File.Exists(job.BundlePath))
            return NotFound();

        if (job.StreamedDownload)
        {
            // An actual streaming ZIP: no second recovery bundle is ever
            // staged in Core appdata. Existing API-key authentication is
            // required, and the response is never cached.
            // ZipArchive currently flushes the last few ZIP entry descriptor
            // bytes synchronously even when using OpenAsync/DisposeAsync.
            // Kestrel disables synchronous response writes by default.
            // Enable only for this authenticated download request; the Core
            // ZIP payload itself is copied using asynchronous I/O.
            var bodyControl = HttpContext.Features.Get<IHttpBodyControlFeature>();
            var originalSync = bodyControl?.AllowSynchronousIO ?? false;
            if (bodyControl is not null)
            {
                bodyControl.AllowSynchronousIO = true;
            }

            try
            {
                Response.ContentType = "application/zip";
                Response.Headers.CacheControl = "no-store";
                Response.Headers.ContentDisposition =
                    "attachment; filename=\"media-vision-recovery.zip\"";
                await ComponentRecoveryCoordinator.StreamCoreDownload(job,
                    Response.Body, HttpContext.RequestAborted);
            }
            finally
            {
                if (bodyControl is not null)
                {
                    bodyControl.AllowSynchronousIO = originalSync;
                }
            }

            return new EmptyResult();
        }

        return PhysicalFile(job.BundlePath, "application/zip",
            "media-vision-recovery.zip", enableRangeProcessing: true);
    }
}
