#pragma warning disable SA1503, SA1513, SA1515, SA1519, SA1117, SA1107, SA1502, CA5389
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MediaVision.Core.Backup
{
    // Privileged internal Core-to-API stream transport. Only the administrator
    // saved origin and these fixed routes are allowed; cookies/CSRF are never
    // returned to the browser or written into a portable backup manifest.
    public sealed class MvApiComponentTransport : IDisposable
    {
        private const long MaximumBytes = 32L * 1024 * 1024 * 1024;
        private readonly HttpClient _http;
        private readonly string _origin;
        private string _csrf;

        private MvApiComponentTransport(string origin)
        {
            _origin = origin;
            _http = new HttpClient(new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseProxy = false,
                UseCookies = true,
                CookieContainer = new CookieContainer(),
                CheckCertificateRevocationList = true
            })
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
        }

        public static async Task<MvApiComponentTransport> Connect(
            string adminUrl, CancellationToken ct)
        {
            if (!Uri.TryCreate(adminUrl, UriKind.Absolute, out var url) ||
                (url.Scheme != "http" && url.Scheme != "https") ||
                url.UserInfo.Length != 0 || url.Query.Length != 0 ||
                url.Fragment.Length != 0 || url.AbsolutePath != "/" ||
                url.Port == 9292 || url.Host.Length > 253 ||
                url.Port <= 0 || url.Port > 65535)
                throw new InvalidOperationException("Configure the independent MV API administrator WebUI origin.");

            var instance = new MvApiComponentTransport(url.GetLeftPart(UriPartial.Authority));
            try
            {
                using var response = await instance._http.GetAsync(
                    instance._origin + "/admin/session", ct);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > 16384)
                    throw new InvalidDataException("MV API admin session was oversized.");
                using var document = JsonDocument.Parse(
                    await response.Content.ReadAsStringAsync(ct));
                instance._csrf = document.RootElement.GetProperty("csrf").GetString();
                if (instance._csrf?.Length != 64)
                    throw new InvalidDataException("Invalid MV API admin session.");
                return instance;
            }
            catch
            {
                instance.Dispose();
                throw;
            }
        }

        public async Task<long> Download(string component, bool config, bool imdb,
            string destination, Action<string, long, long> onProgress,
            CancellationToken ct)
        {
            var path = component switch
            {
                "api" => "/admin/backup/export?config=" +
                    (config ? "true" : "false") + "&imdb=" + (imdb ? "true" : "false"),
                "artwork" => "/admin/artwork/export",
                _ => throw new ArgumentException("Unsupported component.")
            };

            using var response = await _http.GetAsync(_origin + path,
                HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentType?.MediaType != "application/zip" ||
                response.Content.Headers.ContentLength > MaximumBytes)
                throw new InvalidDataException("MV API did not supply a bounded portable ZIP.");

            var total = response.Content.Headers.ContentLength ?? 0L;
            long completed = 0;
            await using var input = await response.Content.ReadAsStreamAsync(ct);
            await using var output = new FileStream(destination, FileMode.CreateNew,
                FileAccess.Write, FileShare.None, 256 * 1024);
            var buffer = new byte[256 * 1024];
            int read;
            while ((read = await input.ReadAsync(buffer.AsMemory(), ct)) != 0)
            {
                if (completed + read > MaximumBytes)
                    throw new InvalidDataException("MV API component download exceeds safe size.");
                await output.WriteAsync(buffer.AsMemory(0, read), ct);
                completed += read;
                onProgress(component == "api" ? "MV API component transfer" :
                    "MVArtwork poster/catalogue transfer", completed, total);
            }
            if (completed != total && total > 0)
                throw new InvalidDataException("MV API component download was truncated.");

            return completed;
        }

        public async Task<string> Upload(string component, bool config, bool imdb,
            string source, Action<string, long, long> onProgress,
            CancellationToken ct)
        {
            var path = component switch
            {
                "api" => "/admin/backup/restore?config=" +
                    (config ? "true" : "false") + "&imdb=" + (imdb ? "true" : "false"),
                "artwork" => "/admin/artwork/import",
                _ => throw new ArgumentException("Unsupported component.")
            };

            var size = new FileInfo(source).Length;
            if (size is < 100 or > MaximumBytes)
                throw new InvalidDataException("Component archive size is unsupported.");

            await using var input = new FileStream(source, FileMode.Open,
                FileAccess.Read, FileShare.Read, 256 * 1024);
            using var request = new HttpRequestMessage(HttpMethod.Post, _origin + path);
            request.Headers.Add("X-MV-Admin-CSRF", _csrf);
            if (component == "api")
                request.Headers.Add("X-MV-Backup-Restore-Confirm",
                    "REPLACE SELECTED COMPONENTS");
            else
                request.Headers.Add("X-MVArtwork-Import-Confirm", "MERGE");
            request.Content = new StreamContent(new ProgressStream(input,
                (processed) => onProgress(component == "api" ?
                    "Restoring MV API components" : "Merging MVArtwork catalogue and posters",
                    processed, size)), 256 * 1024);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
            request.Content.Headers.ContentLength = size;
            using var response = await _http.SendAsync(request,
                HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.Content.Headers.ContentLength > 16384)
                throw new InvalidDataException("MV API restore response was oversized.");
            var text = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException("Independent MV API refused restoration; check its status and source identity.");
            return text;
        }

        public async Task StopImdb(CancellationToken ct)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post,
                _origin + "/admin/database/stop");
            request.Headers.Add("X-MV-Admin-CSRF", _csrf);
            request.Content = new StringContent("{}", System.Text.Encoding.UTF8,
                "application/json");
            using var response = await _http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(
                    "Independent IMDb database could not be stopped safely.");
        }

        public void Dispose() => _http.Dispose();

        // Meter actual transport reads, not simulated timers. No arbitrary
        // filesystem or component data enters the progress log.
        private sealed class ProgressStream : Stream
        {
            private readonly Stream _source;
            private readonly Action<long> _report;
            private long _processed;
            public ProgressStream(Stream source, Action<long> report)
            {
                _source = source; _report = report;
            }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => _source.Length;
            public override long Position { get => _processed; set => throw new NotSupportedException(); }
            public override int Read(byte[] buffer, int offset, int count)
            {
                var read = _source.Read(buffer, offset, count);
                _report(_processed += read);
                return read;
            }
            public override async ValueTask<int> ReadAsync(Memory<byte> buffer,
                CancellationToken cancellationToken = default)
            {
                var count = await _source.ReadAsync(buffer, cancellationToken);
                _report(_processed += count);
                return count;
            }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
    }
}
