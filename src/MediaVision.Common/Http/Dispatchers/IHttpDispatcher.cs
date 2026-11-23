using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace MediaVision.Common.Http.Dispatchers
{
    public interface IHttpDispatcher
    {
        Task<HttpResponse> GetResponseAsync(HttpRequest request, CookieContainer cookies, CancellationToken cancellationToken = default);
    }
}
