using MediaVision.Core.Configuration;
using MediaVision.Http.REST;

namespace MediaVision.Api.V5.Settings;

public class UiSettingsResource : RestResource
{
    // Dates
    public string? ShortDateFormat { get; set; }
    public string? LongDateFormat { get; set; }
    public string? TimeFormat { get; set; }
    public string? TimeZone { get; set; }
    public bool ShowRelativeDates { get; set; }

    public bool EnableColorImpairedMode { get; set; }
    public string? Theme { get; set; }
    public int UiLanguage { get; set; }

    // Global presentation preferences (never manager operational settings).
    public string? LayoutDensity { get; set; }
    public string? UiFontSize { get; set; }
    public string? SidebarSpacing { get; set; }
    public string SidebarSeriesHeadingFont { get; set; } = "inherit";
    public string SidebarSeriesHeadingColor { get; set; } = "#c9dff7";
    public string SidebarSeriesHeadingSize { get; set; } = "inherit";
    public string SidebarMoviesHeadingFont { get; set; } = "inherit";
    public string SidebarMoviesHeadingColor { get; set; } = "#c9dff7";
    public string SidebarMoviesHeadingSize { get; set; } = "inherit";
    public string SidebarSystemHeadingFont { get; set; } = "inherit";
    public string SidebarSystemHeadingColor { get; set; } = "#c9dff7";
    public string SidebarSystemHeadingSize { get; set; } = "inherit";
    public string SidebarSeriesSubmenuSize { get; set; } = "inherit";
    public string SidebarMoviesSubmenuSize { get; set; } = "inherit";
    public string SidebarMvApiSubmenuSize { get; set; } = "inherit";
    public string SidebarSystemSubmenuSize { get; set; } = "inherit";
    public string SidebarMvApiHeadingFont { get; set; } = "inherit";
    public string SidebarMvApiHeadingColor { get; set; } = "#c9dff7";
    public string SidebarMvApiHeadingSize { get; set; } = "inherit";
    public bool ReduceMotion { get; set; }
    public bool ShowTableBorders { get; set; }
    public string CustomAppName { get; set; } = string.Empty;
    public string CustomAppWordColors { get; set; } = "#e7f4ff,#64d1ff";
    public string CustomAppNameFontSize { get; set; } = "18";
    public string HeaderPowerIconStyle { get; set; } = "neonGreen";
    public int TableCellPadding { get; set; } = -1;
    public int PageBodyPadding { get; set; } = -1;
    public int MobilePagePadding { get; set; } = -1;
    public int ControlHorizontalPadding { get; set; } = -1;
    public int ToolbarHorizontalPadding { get; set; } = -1;
    public int FooterPadding { get; set; } = -1;
    public int FormRowSpacing { get; set; } = -1;
    public int PosterGridGap { get; set; } = -1;
    public int SidebarLinkVerticalPadding { get; set; } = -1;
    public int SidebarChildVerticalPadding { get; set; } = -1;
    public int SidebarGrandchildVerticalPadding { get; set; } = -1;
    public int OptimizationActivityRows { get; set; } = 20;
    public int OptimizationActivityHeight { get; set; } = 340;
    public int MvApiActivityRows { get; set; } = 250;
    public int MvApiActivityHeight { get; set; } = 340;
}

public static class UiSettingsResourceMapper
{
    public static UiSettingsResource ToResource(IConfigFileProvider config, IConfigService model)
    {
        return new UiSettingsResource
        {
            ShortDateFormat = model.ShortDateFormat,
            LongDateFormat = model.LongDateFormat,
            TimeFormat = model.TimeFormat,
            TimeZone = model.TimeZone,
            ShowRelativeDates = model.ShowRelativeDates,

            EnableColorImpairedMode = model.EnableColorImpairedMode,
            Theme = config.Theme,
            UiLanguage = model.UILanguage,
            LayoutDensity = model.LayoutDensity,
            UiFontSize = model.UiFontSize,
            SidebarSpacing = model.SidebarSpacing,
            SidebarSeriesHeadingFont = model.SidebarSeriesHeadingFont,
            SidebarSeriesHeadingColor = model.SidebarSeriesHeadingColor,
            SidebarSeriesHeadingSize = model.SidebarSeriesHeadingSize,
            SidebarMoviesHeadingFont = model.SidebarMoviesHeadingFont,
            SidebarMoviesHeadingColor = model.SidebarMoviesHeadingColor,
            SidebarMoviesHeadingSize = model.SidebarMoviesHeadingSize,
            SidebarSystemHeadingFont = model.SidebarSystemHeadingFont,
            SidebarSystemHeadingColor = model.SidebarSystemHeadingColor,
            SidebarSystemHeadingSize = model.SidebarSystemHeadingSize,
            SidebarSeriesSubmenuSize = model.SidebarSeriesSubmenuSize,
            SidebarMoviesSubmenuSize = model.SidebarMoviesSubmenuSize,
            SidebarMvApiSubmenuSize = model.SidebarMvApiSubmenuSize,
            SidebarSystemSubmenuSize = model.SidebarSystemSubmenuSize,
            SidebarMvApiHeadingFont = model.SidebarMvApiHeadingFont,
            SidebarMvApiHeadingColor = model.SidebarMvApiHeadingColor,
            SidebarMvApiHeadingSize = model.SidebarMvApiHeadingSize,
            ReduceMotion = model.ReduceMotion,
            ShowTableBorders = model.ShowTableBorders,
            CustomAppName = model.CustomAppName,
            CustomAppWordColors = model.CustomAppWordColors,
            CustomAppNameFontSize = model.CustomAppNameFontSize,
            HeaderPowerIconStyle = model.HeaderPowerIconStyle,
            TableCellPadding = model.TableCellPadding,
            PageBodyPadding = model.PageBodyPadding,
            MobilePagePadding = model.MobilePagePadding,
            ControlHorizontalPadding = model.ControlHorizontalPadding,
            ToolbarHorizontalPadding = model.ToolbarHorizontalPadding,
            FooterPadding = model.FooterPadding,
            FormRowSpacing = model.FormRowSpacing,
            PosterGridGap = model.PosterGridGap,
            SidebarLinkVerticalPadding = model.SidebarLinkVerticalPadding,
            SidebarChildVerticalPadding = model.SidebarChildVerticalPadding,
            SidebarGrandchildVerticalPadding = model.SidebarGrandchildVerticalPadding,
            OptimizationActivityRows = model.OptimizationActivityRows,
            OptimizationActivityHeight = model.OptimizationActivityHeight,
            MvApiActivityRows = model.MvApiActivityRows,
            MvApiActivityHeight = model.MvApiActivityHeight
        };
    }
}
