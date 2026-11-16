using System;
using MediaVision.Common.Extensions;
using MediaVision.Core.Configuration;

namespace MediaVision.Core.Authentication
{
    public static class AuthenticationConfigurationExtensions
    {
        public static bool IsOidcConfigured(this IConfigFileProvider configFileProvider)
        {
            return configFileProvider.HasOidcSettings() && configFileProvider.IsOidcAuthoritySecure();
        }

        public static bool HasOidcSettings(this IConfigFileProvider configFileProvider)
        {
            return configFileProvider.OidcAuthority.IsNotNullOrWhiteSpace() &&
                   configFileProvider.OidcClientId.IsNotNullOrWhiteSpace() &&
                   configFileProvider.OidcClientSecret.IsNotNullOrWhiteSpace() &&
                   configFileProvider.OidcUserIdentifier.IsNotNullOrWhiteSpace() &&
                   GetOidcScopes(configFileProvider.OidcScopes).Contains("openid");
        }

        public static bool IsOidcAuthoritySecure(this IConfigFileProvider configFileProvider)
        {
            return configFileProvider.OidcAuthority.IsNotNullOrWhiteSpace() &&
                   configFileProvider.OidcAuthority.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        }

        public static string[] GetOidcScopes(string scopes)
        {
            return scopes?.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        }

        public static AuthenticationType EffectiveAuthenticationMethod(this IConfigFileProvider configFileProvider)
        {
            var authenticationMethod = configFileProvider.AuthenticationMethod;

            // "None" is the local-address UI preference, NEVER an anonymous
            // remote authentication scheme. Local bypass is decided separately
            // by UiAuthorizationHandler using a verified peer address.
            if (authenticationMethod == AuthenticationType.None)
            {
                return AuthenticationType.Forms;
            }

            return authenticationMethod == AuthenticationType.Oidc && !configFileProvider.IsOidcConfigured()
                ? AuthenticationType.Forms
                : authenticationMethod;
        }
    }
}
