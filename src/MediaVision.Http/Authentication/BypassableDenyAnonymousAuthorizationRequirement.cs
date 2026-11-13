using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace MediaVision.Http.Authentication
{
    public class BypassableDenyAnonymousAuthorizationRequirement : DenyAnonymousAuthorizationRequirement
    {
    }
}
