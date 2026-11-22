using FluentValidation;
using MediaVision.Core.Configuration;
using MediaVision.Core.Languages;
using MediaVision.Http;

namespace MediaVision.Api.V5.Settings;

[V5ApiController("settings/ui")]
public class UiSettingsController : SettingsController<UiSettingsResource>
{
    public UiSettingsController(IConfigFileProvider configFileProvider, IConfigService configService)
        : base(configFileProvider, configService)
    {
        SharedValidator.RuleFor(c => c.UiLanguage).Custom((value, context) =>
        {
            if (!Language.All.Any(o => o.Id == value))
            {
                context.AddFailure("Invalid UI Language value");
            }
        });

        SharedValidator.RuleFor(c => c.UiLanguage)
                       .GreaterThanOrEqualTo(1)
                       .WithMessage("The UI Language value cannot be less than 1");

        SharedValidator.RuleFor(c => c.LayoutDensity)
                       .Must(value => value is "comfortable" or "compact" or "ultraCompact")
                       .WithMessage("Layout density must be Comfortable, Compact or Ultra Compact.");

        SharedValidator.RuleFor(c => c.UiFontSize)
                       .Must(value => value is "small" or "normal" or "large")
                       .WithMessage("UI text size must be Small, Normal or Large.");

        SharedValidator.RuleFor(c => c.SidebarSpacing)
                       .Must(value => value is "normal" or "compact" or "ultraCompact")
                       .WithMessage("Sidebar spacing must be Normal, Compact or Ultra Compact.");

        SharedValidator.RuleFor(c => c.SidebarSeriesHeadingFont)
                       .Must(value => value is "inherit" or "system" or "arial" or "trebuchet"
                           or "georgia" or "verdana" or "monospace")
                       .WithMessage("Choose a supported sidebar heading font.");

        SharedValidator.RuleFor(c => c.SidebarSeriesHeadingColor)
                       .Matches("^#[0-9A-Fa-f]{6}$")
                       .WithMessage("Sidebar heading colour must be an RGB hex colour (#RRGGBB).");

        SharedValidator.RuleFor(c => c.SidebarSeriesHeadingSize)
                       .Must(value => value == "inherit" ||
                           (int.TryParse(value, out var pixels) && pixels >= 10 && pixels <= 24))
                       .WithMessage("Sidebar heading size must be Default or 10–24px.");

        SharedValidator.RuleFor(c => c.SidebarMoviesHeadingFont)
                       .Must(value => value is "inherit" or "system" or "arial" or "trebuchet"
                           or "georgia" or "verdana" or "monospace")
                       .WithMessage("Choose a supported sidebar heading font.");

        SharedValidator.RuleFor(c => c.SidebarMoviesHeadingColor)
                       .Matches("^#[0-9A-Fa-f]{6}$")
                       .WithMessage("Sidebar heading colour must be an RGB hex colour (#RRGGBB).");

        SharedValidator.RuleFor(c => c.SidebarMoviesHeadingSize)
                       .Must(value => value == "inherit" ||
                           (int.TryParse(value, out var pixels) && pixels >= 10 && pixels <= 24))
                       .WithMessage("Sidebar heading size must be Default or 10–24px.");

        SharedValidator.RuleFor(c => c.SidebarSystemHeadingFont)
                       .Must(value => value is "inherit" or "system" or "arial" or "trebuchet"
                           or "georgia" or "verdana" or "monospace")
                       .WithMessage("Choose a supported sidebar heading font.");

        SharedValidator.RuleFor(c => c.SidebarSystemHeadingColor)
                       .Matches("^#[0-9A-Fa-f]{6}$")
                       .WithMessage("Sidebar heading colour must be an RGB hex colour (#RRGGBB).");

        SharedValidator.RuleFor(c => c.SidebarSystemHeadingSize)
                       .Must(value => value == "inherit" ||
                           (int.TryParse(value, out var pixels) && pixels >= 10 && pixels <= 24))
                       .WithMessage("Sidebar heading size must be Default or 10–24px.");

        SharedValidator.RuleFor(c => c.SidebarMvApiHeadingFont)
                       .Must(value => value is "inherit" or "system" or "arial" or "trebuchet"
                           or "georgia" or "verdana" or "monospace")
                       .WithMessage("Choose a supported MV API heading font.");

        SharedValidator.RuleFor(c => c.SidebarMvApiHeadingColor)
                       .Matches("^#[0-9A-Fa-f]{6}$")
                       .WithMessage("Sidebar heading colour must be an RGB hex colour (#RRGGBB).");

        SharedValidator.RuleFor(c => c.SidebarMvApiHeadingSize)
                       .Must(value => value == "inherit" ||
                           (int.TryParse(value, out var pixels) && pixels >= 10 && pixels <= 24))
                       .WithMessage("Sidebar heading size must be Default or 10–24px.");

        SharedValidator.RuleFor(c => c.SidebarSeriesSubmenuSize)
                       .Must(value => value == "inherit" ||
                           (int.TryParse(value, out var pixels) && pixels >= 10 && pixels <= 24))
                       .WithMessage("Sidebar submenu size must be Default or 10–24px.");

        SharedValidator.RuleFor(c => c.SidebarMoviesSubmenuSize)
                       .Must(value => value == "inherit" ||
                           (int.TryParse(value, out var pixels) && pixels >= 10 && pixels <= 24))
                       .WithMessage("Sidebar submenu size must be Default or 10–24px.");

        SharedValidator.RuleFor(c => c.SidebarMvApiSubmenuSize)
                       .Must(value => value == "inherit" ||
                           (int.TryParse(value, out var pixels) && pixels >= 10 && pixels <= 24))
                       .WithMessage("Sidebar submenu size must be Default or 10–24px.");

        SharedValidator.RuleFor(c => c.SidebarSystemSubmenuSize)
                       .Must(value => value == "inherit" ||
                           (int.TryParse(value, out var pixels) && pixels >= 10 && pixels <= 24))
                       .WithMessage("Sidebar submenu size must be Default or 10–24px.");

        SharedValidator.RuleFor(c => c.CustomAppName)
                       .Must(value => value == null || (value.Length <= 48 &&
                           value.All(c => !char.IsControl(c))))
                       .WithMessage("Custom app name must contain at most 48 printable characters.");

        SharedValidator.RuleFor(c => c.CustomAppWordColors)
                       .Must(value => value != null &&
                           global::System.Text.RegularExpressions.Regex.IsMatch(value,
                               @"^#[0-9A-Fa-f]{6}(,#[0-9A-Fa-f]{6}){0,6}$"))
                       .WithMessage("Choose one to seven valid word colours (#RRGGBB).");

        SharedValidator.RuleFor(c => c.CustomAppNameFontSize)
                       .Must(value => value is "14" or "16" or "18" or "20" or "22" or "24" or "26")
                       .WithMessage("Choose a branding font size from 14 to 26 pixels.");

        SharedValidator.RuleFor(c => c.HeaderPowerIconStyle)
                       .Must(value => value is "neonBlue" or "neonGradient" or "neonGreen" or "neonAmber"
                           or "glowingButton" or "roundedSquare" or "filledGlow" or "dualRing")
                       .WithMessage("Choose an available power icon style.");

        SharedValidator.RuleFor(c => c.OptimizationActivityRows)
                       .InclusiveBetween(5, 500)
                       .WithMessage("Activity row count must be between 5 and 500.");

        SharedValidator.RuleFor(c => c.OptimizationActivityHeight)
                       .InclusiveBetween(160, 1200)
                       .WithMessage("Activity panel height must be between 160 and 1200 pixels.");

        SharedValidator.RuleFor(c => c.MvApiActivityRows)
                       .Must(value => value is 50 or 100 or 250 or 500)
                       .WithMessage("MV API recent lookup limit must be 50, 100, 250 or 500.");

        SharedValidator.RuleFor(c => c.MvApiActivityHeight)
                       .InclusiveBetween(160, 1200)
                       .WithMessage("MV API recent lookup panel height must be between 160 and 1200 pixels.");

        SharedValidator.RuleFor(c => c.TableCellPadding)
                       .InclusiveBetween(-1, 32)
                       .WithMessage("TableCellPadding must use -1 for the preset or 0–32 pixels.");

        SharedValidator.RuleFor(c => c.PageBodyPadding)
                       .InclusiveBetween(-1, 64)
                       .WithMessage("PageBodyPadding must use -1 for the preset or 0–64 pixels.");

        SharedValidator.RuleFor(c => c.MobilePagePadding)
                       .InclusiveBetween(-1, 40)
                       .WithMessage("MobilePagePadding must use -1 for the preset or 0–40 pixels.");

        SharedValidator.RuleFor(c => c.ControlHorizontalPadding)
                       .InclusiveBetween(-1, 40)
                       .WithMessage("ControlHorizontalPadding must use -1 for the preset or 0–40 pixels.");

        SharedValidator.RuleFor(c => c.ToolbarHorizontalPadding)
                       .InclusiveBetween(-1, 64)
                       .WithMessage("ToolbarHorizontalPadding must use -1 for the preset or 0–64 pixels.");

        SharedValidator.RuleFor(c => c.FooterPadding)
                       .InclusiveBetween(-1, 64)
                       .WithMessage("FooterPadding must use -1 for the preset or 0–64 pixels.");

        SharedValidator.RuleFor(c => c.FormRowSpacing)
                       .InclusiveBetween(-1, 64)
                       .WithMessage("FormRowSpacing must use -1 for the preset or 0–64 pixels.");

        SharedValidator.RuleFor(c => c.PosterGridGap)
                       .InclusiveBetween(-1, 48)
                       .WithMessage("PosterGridGap must use -1 for the preset or 0–48 pixels.");

        SharedValidator.RuleFor(c => c.SidebarLinkVerticalPadding)
                       .InclusiveBetween(-1, 24)
                       .WithMessage("SidebarLinkVerticalPadding must use -1 for the preset or 0–24 pixels.");

        SharedValidator.RuleFor(c => c.SidebarChildVerticalPadding)
                       .InclusiveBetween(-1, 24)
                       .WithMessage("SidebarChildVerticalPadding must use -1 for the preset or 0–24 pixels.");

        SharedValidator.RuleFor(c => c.SidebarGrandchildVerticalPadding)
                       .InclusiveBetween(-1, 24)
                       .WithMessage("SidebarGrandchildVerticalPadding must use -1 for the preset or 0–24 pixels.");
    }

    protected override UiSettingsResource ToResource(IConfigFileProvider configFile, IConfigService model)
    {
        return UiSettingsResourceMapper.ToResource(configFile, model);
    }
}
