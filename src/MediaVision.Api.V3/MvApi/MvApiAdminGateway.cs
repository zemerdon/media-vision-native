using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MediaVision.Api.V3.MvApi
{
    // The standalone API WebUI is passwordless and uses a session/CSRF pair.
    // Keep all sessions on the Media Vision server, not in the browser.
    public sealed class MvApiAdminGateway
    {
        private readonly SemaphoreSlim _gate = new(1, 1);
        private HttpClient _client;
        private string _csrf;
        private string _target;

        private static readonly HashSet<string> Reads = new(StringComparer.Ordinal)
        {
            "keys", "activity", "database", "database/job", "database/schedule",
            "artwork/status", "artwork/job", "artwork/items", "artwork/choices",
            "artwork/activity", "artwork/library/status", "artwork/library/stale", "artwork/releases",
            "updates", "updates/control", "updates/local/check", "backup/components"
        };

        private static readonly HashSet<string> Writes = new(StringComparer.Ordinal)
        {
            "keys", "database/check", "database/verify", "database/download-all",
            "database/build", "database/cancel", "database/start", "database/stop",
            "database/schedule", "artwork/scan", "artwork/pause", "artwork/resume",
            "artwork/refresh", "artwork/upload", "artwork/choose",
            "artwork/download-selected", "artwork/repair-unit",
            "artwork/install", "artwork/upgrade", "artwork/reinstall",
            "artwork/uninstall", "artwork/library/request",
            "artwork/library/options", "artwork/library/stop", "artwork/library/remove-stale",
            "updates/install", "updates/settings", "updates/history/clear"
        };

        public static bool TryNormalizeUrl(string value, out string normalized)
        {
            normalized = string.Empty;
            if (!Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) ||
                (uri.Scheme != "http" && uri.Scheme != "https") ||
                uri.UserInfo.Length != 0 || uri.Query.Length != 0 ||
                uri.Fragment.Length != 0 || uri.AbsolutePath != "/" ||
                uri.Host.Length > 253 || uri.Port == 9292 ||
                uri.Port <= 0 || uri.Port > 65535)
            {
                return false;
            }

            normalized = uri.GetLeftPart(UriPartial.Authority);
            return true;
        }

        public static bool IsAllowed(string path, string method)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Length > 200 ||
                path.Contains("..") || path.Contains('%') ||
                path.Contains('?') || path.Contains('#') ||
                path.Contains('\\') || path.StartsWith('/') || path.EndsWith('/'))
            {
                return false;
            }

            if (method == "GET")
            {
                return Reads.Contains(path);
            }

            if (method != "POST")
            {
                return false;
            }

            return Writes.Contains(path) ||
                Regex.IsMatch(path, @"^keys/[A-Za-z0-9_-]{1,100}/(rotate|revoke|delete)$") ||
                Regex.IsMatch(path, @"^database/download/(title.basics|title.akas|title.ratings|title.crew|title.principals|name.basics|title.episode)$") ||
                Regex.IsMatch(path, @"^database/datasets/(title.basics|title.akas|title.ratings|title.crew|title.principals|name.basics|title.episode)/url$");
        }

        public async Task<GatewayResponse> Call(
            string adminUrl,
            string path,
            string method,
            string query,
            string json,
            CancellationToken ct)
        {
            if (!TryNormalizeUrl(adminUrl, out var origin) || !IsAllowed(path, method))
            {
                return new(400, "{\"error\":\"Invalid MV API request.\"}");
            }

            await _gate.WaitAsync(ct);
            try
            {
                if (_client == null || _target != origin)
                {
                    _client?.Dispose();
                    _client = new HttpClient(new HttpClientHandler
                    {
                        AllowAutoRedirect = false,
                        UseProxy = false,
                        UseCookies = true,
                        CheckCertificateRevocationList = true,
                        CookieContainer = new CookieContainer()
                    })
                    {
                        Timeout = TimeSpan.FromSeconds(30),
                        MaxResponseContentBufferSize = 2 * 1024 * 1024
                    };
                    _csrf = null;
                    _target = origin;
                }

                // The standalone passwordless admin cookie expires independently
                // of the APP. Retry an idempotent GET once after a 401, obtaining
                // a fresh cookie/CSRF pair; never replay a POST that might mutate
                // API keys, IMDb databases, download queues or artwork.
                for (var attempt = 0; attempt < (method == "GET" ? 2 : 1); attempt++)
                {
                    if (_csrf == null)
                    {
                        using var session = await _client.GetAsync(origin + "/admin/session", ct);
                        if (!session.IsSuccessStatusCode)
                        {
                            return new(502, "{\"error\":\"MV API session unavailable.\"}");
                        }

                        using var doc = JsonDocument.Parse(await session.Content.ReadAsStringAsync(ct));
                        if (!doc.RootElement.TryGetProperty("csrf", out var csrf) ||
                            csrf.ValueKind != JsonValueKind.String || csrf.GetString()?.Length != 64)
                        {
                            return new(502, "{\"error\":\"MV API admin session not recognised.\"}");
                        }

                        _csrf = csrf.GetString();
                    }

                    using var request = new HttpRequestMessage(new HttpMethod(method),
                        origin + "/admin/" + path + (method == "GET" ? query : ""));
                    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    if (method == "POST")
                    {
                        request.Headers.Add("X-MV-Admin-CSRF", _csrf);
                        request.Content = new StringContent(json ?? "{}", Encoding.UTF8, "application/json");
                    }

                    using var response = await _client.SendAsync(request, ct);
                    if (response.StatusCode == HttpStatusCode.Unauthorized)
                    {
                        _csrf = null;
                        if (method == "GET" && attempt == 0)
                        {
                            continue;
                        }

                        return new(503, "{\"error\":\"MV API session expired; retry.\"}");
                    }

                    if (response.Content.Headers.ContentType?.MediaType != "application/json" ||
                        response.Content.Headers.ContentLength > 2 * 1024 * 1024)
                    {
                        return new(502, "{\"error\":\"Unexpected MV API reply.\"}");
                    }

                    var bytes = await response.Content.ReadAsByteArrayAsync(ct);
                    if (bytes.Length > 2 * 1024 * 1024)
                    {
                        return new(502, "{\"error\":\"MV API reply too large.\"}");
                    }

                    return new((int)response.StatusCode, Encoding.UTF8.GetString(bytes));
                }

                return new(503, "{\"error\":\"MV API session unavailable.\"}");
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
                                       or JsonException or InvalidOperationException)
            {
                _csrf = null;
                return new(503, "{\"error\":\"Cannot reach MV API administration WebUI.\"}");
            }
            finally
            {
                _gate.Release();
            }
        }
    }

    public sealed record GatewayResponse(int Status, string Json);
}
