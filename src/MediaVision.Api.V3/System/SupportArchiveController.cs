#pragma warning disable SA1117 // Keep readable constructor/response argument wrapping.
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Common.Extensions;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.System
{
    [V3ApiController("system/support")]
    public sealed class SupportArchiveController : Controller
    {
        private readonly IAppFolderInfo _folders;

        public SupportArchiveController(IAppFolderInfo folders)
        {
            _folders = folders;
        }

        [HttpGet("archive")]
        public IActionResult DownloadArchive()
        {
            Response.Headers.CacheControl = "private, no-store";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            var zip = SupportArchiveBuilder.Build(
                _folders.GetLogFolder(), _folders.GetUpdateLogFolder(),
                BuildInfo.Version.ToString());
            return File(zip, "application/zip", "media-vision-support.zip");
        }
    }
}
