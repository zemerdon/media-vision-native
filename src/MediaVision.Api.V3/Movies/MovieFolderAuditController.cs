using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using MediaVision.Core.Movies.Importing;
using MediaVision.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Movies;

[V3ApiController("movie/folder-audit")]
public class MovieFolderAuditController : Controller
{
    private readonly IMovieFolderAuditService _audit;

    public MovieFolderAuditController(IMovieFolderAuditService audit)
    {
        _audit = audit;
    }

    [HttpGet("roots")]
    public List<MovieFolderAuditRoot> Roots() => _audit.Roots();

    [HttpGet]
    public ActionResult<MovieFolderAuditResult> Scan([FromQuery] int rootId, CancellationToken cancellationToken)
    {
        try
        {
            return _audit.Scan(rootId, cancellationToken);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return BadRequest(new { message = "The configured Movie root is unavailable, linked or could not be read." });
        }
    }

    public sealed record RenameBatchRequest(int RootId, List<MovieFolderRenameItem> Items);

    [HttpPost("rename-batch")]
    public IActionResult RenameBatch([FromBody] RenameBatchRequest request, CancellationToken cancellationToken)
    {
        if (request == null)
        {
            return BadRequest(new { message = "Select reviewed folder corrections." });
        }

        try
        {
            Response.ContentType = "application/x-ndjson; charset=utf-8";
            Response.Headers.CacheControl = "no-store";
            Response.Headers["X-Accel-Buffering"] = "no";
            var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            Action<MovieFolderRenameProgress> onProgress = progress =>
            {
                Response.WriteAsync(JsonSerializer.Serialize(progress, jsonOptions) + "\n", cancellationToken).GetAwaiter().GetResult();
                Response.Body.FlushAsync(cancellationToken).GetAwaiter().GetResult();
            };
            _audit.RenameBatch(request.RootId, request.Items, onProgress, cancellationToken);
            return new EmptyResult();
        }
        catch (Exception ex) when (!Response.HasStarted && (ex is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException))
        {
            Response.ContentType = null;
            return Conflict(new { message = ex is InvalidOperationException ? ex.Message : "The batch could not be started. Scan again." });
        }
    }

    public sealed record RenameRequest(int RootId, string Folder, string Token);

    [HttpPost("rename")]
    public IActionResult Rename([FromBody] RenameRequest request)
    {
        if (request == null)
        {
            return BadRequest(new { message = "Select a reviewed folder correction." });
        }

        try
        {
            return Ok(new { folder = _audit.Rename(request.RootId, request.Folder, request.Token) });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Conflict(new { message = "The folder could not be renamed. Check permissions and scan again. No overwrite or merge is allowed." });
        }
    }
}
