using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using MediaVision.Core.Configuration;
using MediaVision.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.MvApi
{
    [V3ApiController("mvapi")]
    public sealed class MvApiAdminController : Controller
    {
        private static readonly MvApiAdminGateway Gateway = new();
        private readonly IConfigService _config;

        public MvApiAdminController(IConfigService config)
        {
            _config = config;
        }

        [HttpGet("connection")]
        public object Connection() => new
        {
            adminUrl = _config.MvApiAdminUrl,
            configured = !string.IsNullOrWhiteSpace(_config.MvApiAdminUrl),
            passwordless = true
        };

        public sealed class ConnectionRequest
        {
            public string AdminUrl { get; set; }
        }

        [HttpPut("connection")]
        public IActionResult SaveConnection([FromBody] ConnectionRequest request)
        {
            if (request?.AdminUrl == null)
            {
                return BadRequest(new { error = "Enter the MV API WebUI URL." });
            }

            var url = request.AdminUrl.Trim();
            if (url.Length > 0)
            {
                if (!MvApiAdminGateway.TryNormalizeUrl(url, out var normalized))
                {
                    return BadRequest(new { error = "Expected http://host:9393 or https://host:port, without a path, credentials, or query." });
                }

                url = normalized;
            }

            _config.MvApiAdminUrl = url;
            return Ok(new { adminUrl = url, configured = url.Length > 0, passwordless = true });
        }

        [HttpPost("connection/test")]
        public async Task<IActionResult> TestConnection([FromBody] ConnectionRequest request)
        {
            // Probe the submitted address, not the saved connection; never persist it.
            if (request?.AdminUrl == null ||
                !MvApiAdminGateway.TryNormalizeUrl(request.AdminUrl, out var origin))
            {
                return BadRequest(new
                {
                    connected = false,
                    message = "Enter a valid MV API WebUI origin (HTTP(S), port 9393); port 9292 is for client metadata."
                });
            }

            var reply = await Gateway.Call(origin, "keys", "GET", "", null, HttpContext.RequestAborted);
            return Ok(new
            {
                connected = reply.Status == 200,
                message = reply.Status == 200
                    ? "Connection successful. MV API WebUI is reachable and its admin session is valid. Nothing was saved."
                    : "Could not connect to the MV API WebUI or validate its administrator session. Nothing was saved."
            });
        }

        [HttpGet("status")]
        public async Task<IActionResult> Status()
        {
            var url = _config.MvApiAdminUrl;
            if (string.IsNullOrWhiteSpace(url))
            {
                return Ok(new
                {
                    configured = false,
                    connected = false,
                    message = "MV API is not configured."
                });
            }

            var reply = await Gateway.Call(url, "keys", "GET", "", null, HttpContext.RequestAborted);
            return Ok(new
            {
                configured = true, connected = reply.Status == 200,
                message = reply.Status == 200 ?
                    "MV API administration connected." :
                    "MV API WebUI is unavailable or incompatible."
            });
        }

        [HttpGet("data/{**path}")]
        public Task<IActionResult> Read(string path) => Forward(path, "GET");

        [HttpPost("data/{**path}")]
        public Task<IActionResult> Write(string path) => Forward(path, "POST");

        private async Task<IActionResult> Forward(string path, string method)
        {
            var url = _config.MvApiAdminUrl;
            if (string.IsNullOrWhiteSpace(url))
            {
                return StatusCode(503, new { error = "Configure MV API first." });
            }

            if (!MvApiAdminGateway.IsAllowed(path, method))
            {
                return NotFound();
            }

            string body = null;
            if (method == "POST")
            {
                if (!Request.HasJsonContentType())
                {
                    return StatusCode(415, new { error = "JSON required." });
                }

                if (Request.ContentLength > 262144)
                {
                    return StatusCode(413, new { error = "Request too large." });
                }

                // Bound streamed/chunked requests as well as known-length bodies.
                using var bounded = new MemoryStream();
                var buffer = new byte[8192];
                int read;
                while ((read = await Request.Body.ReadAsync(
                    buffer.AsMemory(), HttpContext.RequestAborted)) != 0)
                {
                    if (bounded.Length + read > 262144)
                    {
                        return StatusCode(413, new { error = "Request too large." });
                    }

                    await bounded.WriteAsync(
                        buffer.AsMemory(0, read), HttpContext.RequestAborted);
                }

                body = Encoding.UTF8.GetString(bounded.ToArray());
            }

            var reply = await Gateway.Call(
                url,
                path,
                method,
                method == "GET" ? Request.QueryString.Value : "",
                body,
                HttpContext.RequestAborted);
            return new ContentResult
            {
                Content = reply.Json,
                ContentType = "application/json",
                StatusCode = reply.Status
            };
        }
    }
}
