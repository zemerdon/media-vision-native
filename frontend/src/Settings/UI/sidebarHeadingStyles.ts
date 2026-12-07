import type { UiSettingsModel } from './useUiSettings';

export const SIDEBAR_HEADING_FONTS = [
  { key: 'inherit', value: 'Use current UI font' },
  { key: 'system', value: 'System Sans' },
  { key: 'arial', value: 'Arial' },
  { key: 'trebuchet', value: 'Trebuchet MS' },
  { key: 'verdana', value: 'Verdana' },
  { key: 'georgia', value: 'Georgia' },
  { key: 'monospace', value: 'Monospace' },
] as const;

// Bundled/system-safe CSS stacks; no font downloads or arbitrary CSS.
const fontStacks: Record<string, string> = {
  inherit: 'inherit',
  system: 'system-ui, sans-serif',
  arial: 'Arial, Helvetica, sans-serif',
  trebuchet: '"Trebuchet MS", Arial, sans-serif',
  verdana: 'Verdana, Geneva, sans-serif',
  georgia: 'Georgia, "Times New Roman", serif',
  monospace: 'ui-monospace, SFMono-Regular, Consolas, monospace',
};

// Explicit heading sizes are bounded; inherit preserves the UI default.
export const SIDEBAR_HEADING_SIZES = [
  { key: 'inherit', value: 'Default UI size' },
  ...Array.from({ length: 15 }, (_, index) => ({
    key: String(index + 10),
    value: `${index + 10}px`,
  })),
];

export type SidebarHeading = 'Series' | 'Movies' | 'MvApi' | 'System';

export const SIDEBAR_HEADINGS: SidebarHeading[] = [
  'Series',
  'Movies',
  'MvApi',
  'System',
];

export type HeadingSettings = Partial<UiSettingsModel>;

export function applySidebarHeadingStyles(
  style: Pick<CSSStyleDeclaration, 'setProperty' | 'removeProperty'>,
  settings: HeadingSettings | null | undefined
) {
  for (const section of SIDEBAR_HEADINGS) {
    const name = section.toLowerCase();
    const fontName = `sidebar${section}HeadingFont` as keyof UiSettingsModel;
    const colorName = `sidebar${section}HeadingColor` as keyof UiSettingsModel;
    const sizeName = `sidebar${section}HeadingSize` as keyof UiSettingsModel;
    const submenuSizeName =
      `sidebar${section}SubmenuSize` as keyof UiSettingsModel;
    const submenuSize = settings?.[submenuSizeName];
    const font = settings?.[fontName];
    const color = settings?.[colorName];
    const size = settings?.[sizeName];
    const fontCssName = `--mv-sidebar-${name}-heading-font`;
    const colorCssName = `--mv-sidebar-${name}-heading-color`;
    const sizeCssName = `--mv-sidebar-${name}-heading-size`;
    const submenuSizeCssName = `--mv-sidebar-${name}-submenu-size`;

    if (typeof font === 'string' && fontStacks[font]) {
      style.setProperty(fontCssName, fontStacks[font]);
    } else {
      style.removeProperty(fontCssName);
    }

    if (typeof color === 'string' && /^#[0-9a-fA-F]{6}$/.test(color)) {
      style.setProperty(colorCssName, color);
    } else {
      style.removeProperty(colorCssName);
    }

    const pixels =
      typeof size === 'string' && /^(?:1[0-9]|2[0-4])$/.test(size)
        ? Number(size)
        : NaN;

    if (Number.isInteger(pixels) && pixels >= 10 && pixels <= 24) {
      style.setProperty(sizeCssName, `${pixels}px`);
    } else {
      style.removeProperty(sizeCssName);
    }

    const submenuPixels =
      typeof submenuSize === 'string' && /^(?:1[0-9]|2[0-4])$/.test(submenuSize)
        ? Number(submenuSize)
        : NaN;

    if (
      Number.isInteger(submenuPixels) &&
      submenuPixels >= 10 &&
      submenuPixels <= 24
    ) {
      style.setProperty(submenuSizeCssName, `${submenuPixels}px`);
    } else {
      style.removeProperty(submenuSizeCssName);
    }
  }
}
