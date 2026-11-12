using FluentValidation;
using MediaVision.Common.Disk;
using MediaVision.Common.Extensions;
using MediaVision.Common.Network;
using MediaVision.Core.Authentication;
using MediaVision.Core.Configuration;
using MediaVision.Core.Validation;
using MediaVision.Core.Validation.Paths;
using MediaVision.Http;
using MediaVision.Http.Validation;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MediaVision.Api.V5.Settings;

[V5ApiController("settings/general")]
public class GeneralSettingsController : SettingsController<GeneralSettingsResource>
{
    private const string PrivateValue = "********";

    private readonly IConfigFileProvider _configFileProvider;
    private readonly IUserService _userService;

    public GeneralSettingsController(IConfigFileProvider configFileProvider,
                                IConfigService configService,
                                IUserService userService,
                                IDiskProvider diskProvider,
                                OidcAuthorityValidator oidcAuthorityValidator)
        : base(configFileProvider, configService)
    {
        _configFileProvider = configFileProvider;
        _userService = userService;

        SharedValidator.RuleFor(c => c.BindAddress)
                       .ValidIpAddress()
                       .When(c => c.BindAddress != "*" && c.BindAddress != "localhost");

        SharedValidator.RuleFor(c => c.Port).ValidPort();

        SharedValidator.RuleFor(c => c.AllowedHosts).NotNull();

        SharedValidator.RuleFor(c => c.AllowedHosts)
                       .Must(h => AllowedHostsParser.Parse(h).Any())
                       .When(c => c.AuthenticationRequired != AuthenticationRequiredType.Enabled)
                       .WithMessage("Allowed Hosts is required when 'Authentication Required' is not 'Enabled'");

        SharedValidator.RuleFor(c => c.AllowedHosts)
                       .ValidHosts()
                       .When(c => c.AllowedHosts.IsNotNullOrWhiteSpace());

        SharedValidator.RuleFor(c => c.UrlBase).ValidUrlBase();
        SharedValidator.RuleFor(c => c.TrustedNetworks).ValidIpNetworks();
        SharedValidator.RuleFor(c => c.InstanceName).StartsOrEndsWithMediaVision();

        SharedValidator.RuleFor(c => c.Username).NotEmpty().When(c => c.AuthenticationMethod == AuthenticationType.Forms);
        SharedValidator.RuleFor(c => c.Password).NotEmpty().When(c => c.AuthenticationMethod == AuthenticationType.Forms);

        SharedValidator.RuleFor(c => c.AuthenticationMethod)
            .Must((resource, method) => method != AuthenticationType.None ||
                resource.AuthenticationRequired == AuthenticationRequiredType.DisabledForLocalAddresses)
            .WithMessage("None is only permitted with Disabled for Local Addresses; remote users still need Forms login.");

        SharedValidator.RuleFor(c => c.AuthenticationMethod)
            .Must((resource, method) => method != AuthenticationType.None ||
                ((_userService.FindUser() != null) ||
                 (resource.Username.IsNotNullOrWhiteSpace() && resource.Password.IsNotNullOrWhiteSpace())))
            .WithMessage("Configure a Forms username and password before enabling local-only no-login mode, so remote access remains protected.");

        SharedValidator.RuleFor(c => c.AuthenticationMethod)
#pragma warning disable CS0618 // Type or member is obsolete
            .NotEqual(AuthenticationType.Basic)
#pragma warning restore CS0618 // Type or member is obsolete
            .WithMessage("'Basic' is no longer supported, switch to 'Forms' instead.");

        SharedValidator.RuleFor(c => c.PasswordConfirmation)
            .Must((resource, p) => IsMatchingPassword(resource)).WithMessage("Must match Password");

        SharedValidator.RuleFor(c => c.OidcAuthority)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(c => c is not null && c.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            .WithMessage("OIDC Authority must start with 'https://'")
            .When(c => c.AuthenticationMethod == AuthenticationType.Oidc)
            .WithName("OIDC Authority");

        SharedValidator.RuleFor(c => c.OidcAuthority)
            .SetValidator(oidcAuthorityValidator)
            .When(c => c.AuthenticationMethod == AuthenticationType.Oidc &&
                       c.OidcAuthority != _configFileProvider.OidcAuthority)
            .WithName("OIDC Authority");

        SharedValidator.RuleFor(c => c.OidcClientId).NotEmpty()
            .When(c => c.AuthenticationMethod == AuthenticationType.Oidc)
            .WithName("OIDC Client ID");

        SharedValidator.RuleFor(c => c.OidcClientSecret).NotEmpty()
            .When(c => c.AuthenticationMethod == AuthenticationType.Oidc)
            .WithName("OIDC Client Secret");

        SharedValidator.RuleFor(c => c.OidcUserIdentifier).NotEmpty()
            .When(c => c.AuthenticationMethod == AuthenticationType.Oidc)
            .WithName("OIDC User");

        SharedValidator.RuleFor(c => c.OidcScopes)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(c => AuthenticationConfigurationExtensions.GetOidcScopes(c).Contains("openid"))
            .WithMessage("OIDC Scopes must include 'openid'")
            .When(c => c.AuthenticationMethod == AuthenticationType.Oidc)
            .WithName("OIDC Scopes");

        SharedValidator.RuleFor(c => c.SslPort).ValidPort().When(c => c.EnableSsl);
        SharedValidator.RuleFor(c => c.SslPort).NotEqual(c => c.Port).When(c => c.EnableSsl);

        SharedValidator.RuleFor(c => c.SslCertPath)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .IsValidPath()
            .SetValidator(new FileExistsValidator(diskProvider))
            .IsValidCertificate()
            .When(c => c.EnableSsl);

        SharedValidator.RuleFor(c => c.SslKeyPath)
            .NotEmpty()
            .IsValidPath()
            .SetValidator(new FileExistsValidator(diskProvider))
            .When(c => c.SslKeyPath.IsNotNullOrWhiteSpace());

        SharedValidator.RuleFor(c => c.LogSizeLimit).InclusiveBetween(1, 10);

        SharedValidator.RuleFor(c => c.Branch).NotEmpty().WithMessage("Branch name is required, 'main' is the default");

        SharedValidator.RuleFor(c => c.BackupFolder).IsValidPath().When(c => Path.IsPathRooted(c.BackupFolder));
        SharedValidator.RuleFor(c => c.BackupInterval).InclusiveBetween(1, 7);
        SharedValidator.RuleFor(c => c.BackupRetention).InclusiveBetween(1, 90);
    }

    private bool IsMatchingPassword(GeneralSettingsResource resource)
    {
        var user = _userService.FindUser();

        if (user != null && user.Password == resource.Password)
        {
            return true;
        }

        if (resource.Password == resource.PasswordConfirmation)
        {
            return true;
        }

        return false;
    }

    protected override GeneralSettingsResource ToResource(IConfigFileProvider configFile, IConfigService model)
    {
        var resource = GeneralSettingsResourceMapper.ToResource(configFile, model);

        var user = _userService.FindUser();

        resource.Username = user?.Username ?? string.Empty;
        resource.Password = user?.Password ?? string.Empty;
        resource.PasswordConfirmation = string.Empty;

        // Prevent the OIDC client secret from being exposed
        resource.OidcClientSecret = configFile.OidcClientSecret.IsNullOrWhiteSpace() ? string.Empty : PrivateValue;

        return resource;
    }

    public override Results<Accepted<GeneralSettingsResource>, NotFound> SaveSettings(GeneralSettingsResource resource)
    {
        resource.TrustedNetworks = IPNetworkParser.NormalizeList(resource.TrustedNetworks);

        if (resource.Username.IsNotNullOrWhiteSpace() && resource.Password.IsNotNullOrWhiteSpace())
        {
            _userService.Upsert(resource.Username, resource.Password);
        }

        // Don't persist the OIDC client secret placeholder
        if (resource.OidcClientSecret == PrivateValue)
        {
            resource.OidcClientSecret = _configFileProvider.OidcClientSecret;
        }

        return base.SaveSettings(resource);
    }
}
