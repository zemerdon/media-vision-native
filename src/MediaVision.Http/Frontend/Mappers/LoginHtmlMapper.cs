using System;
using System.IO;
using MediaVision.Common.Disk;
using MediaVision.Common.EnvironmentInfo;
using MediaVision.Core.Authentication;
using MediaVision.Core.Configuration;
using Microsoft.AspNetCore.Http;
using NLog;

namespace MediaVision.Http.Frontend.Mappers
{
    public class LoginHtmlMapper : HtmlMapperBase
    {
        private readonly IAppFolderInfo _appFolderInfo;
        private readonly IConfigFileProvider _configFileProvider;

        public LoginHtmlMapper(IAppFolderInfo appFolderInfo,
                               IDiskProvider diskProvider,
                               Lazy<ICacheBreakerProvider> cacheBreakProviderFactory,
                               IConfigFileProvider configFileProvider,
                               Logger logger)
            : base(diskProvider, configFileProvider, cacheBreakProviderFactory, logger)
        {
            _appFolderInfo = appFolderInfo;
            _configFileProvider = configFileProvider;
        }

        protected override string FolderPath => Path.Combine(_appFolderInfo.StartUpFolder, _configFileProvider.UiFolder);
        protected override string HtmlPath => Path.Combine(FolderPath, "login.html");

        protected override string MapPath(string resourceUrl)
        {
            return HtmlPath;
        }

        public override bool CanHandle(string resourceUrl)
        {
            return resourceUrl.StartsWith("/login");
        }

        protected override string GetHtmlText(HttpContext context)
        {
            var html = base.GetHtmlText(context);
            var theme = _configFileProvider.Theme;
            var authMethod = _configFileProvider.EffectiveAuthenticationMethod().ToString().ToLowerInvariant();

            if (_configFileProvider.AuthenticationMethod == AuthenticationType.Oidc &&
                !_configFileProvider.IsOidcConfigured())
            {
                authMethod += " oidc-misconfigured";
            }

            html = html.Replace("_THEME_", theme);
            html = html.Replace("_AUTH_METHOD_", authMethod);

            return html;
        }
    }
}
