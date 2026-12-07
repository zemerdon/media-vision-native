using System.Net;
using System.Threading.Tasks;
using MediaVision.Common.Extensions;
using MediaVision.Core.Authentication;
using MediaVision.Core.Configuration;
using MediaVision.Core.Configuration.Events;
using MediaVision.Core.Messaging.Events;
using MediaVision.Http.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;

namespace MediaVision.Http.Authentication
{
    public class UiAuthorizationHandler : AuthorizationHandler<BypassableDenyAnonymousAuthorizationRequirement>, IAuthorizationRequirement, IHandle<ConfigSavedEvent>
    {
        private readonly IConfigFileProvider _configService;
        private static AuthenticationRequiredType _authenticationRequired;

        public UiAuthorizationHandler(IConfigFileProvider configService)
        {
            _configService = configService;
            _authenticationRequired = configService.AuthenticationRequired;
        }

        protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, BypassableDenyAnonymousAuthorizationRequirement requirement)
        {
            if (_authenticationRequired == AuthenticationRequiredType.DisabledForLocalAddresses)
            {
                if (context.Resource is HttpContext httpContext &&
                    IPAddress.TryParse(httpContext.GetRemoteIP(), out var ipAddress) &&
                    IsClientAddressKnown(httpContext))
                {
                    if (ipAddress.IsLocalAddress() ||
                        (_configService.TrustCgnatIpAddresses && ipAddress.IsCgnatIpAddress()))
                    {
                        context.Succeed(requirement);
                    }
                }
            }
            else if (_authenticationRequired == AuthenticationRequiredType.DisabledForLocalhost)
            {
                if (context.Resource is HttpContext httpContext &&
                    IPAddress.TryParse(httpContext.GetRemoteIP(), out var ipAddress) &&
                    IPAddress.IsLoopback(ipAddress))
                {
                    context.Succeed(requirement);
                }
            }

            return Task.CompletedTask;
        }

        private static bool IsClientAddressKnown(HttpContext httpContext)
        {
            // A forwarded-header middleware may CONSUME X-Forwarded-For
            // and replace RemoteIpAddress with the asserted client address.
            // X-Original-For is the middleware's evidence of that operation.
            // Conservatively require Forms login through all proxies, even
            // trusted ones; only direct local peers can bypass the login.
            return !httpContext.Request.Headers.ContainsKey(ForwardedHeadersDefaults.XForwardedForHeaderName) &&
                   !httpContext.Request.Headers.ContainsKey(ForwardedHeadersDefaults.XOriginalForHeaderName) &&
                   !httpContext.Request.Headers.ContainsKey("Forwarded");
        }

        public void Handle(ConfigSavedEvent message)
        {
            _authenticationRequired = _configService.AuthenticationRequired;
        }
    }
}
