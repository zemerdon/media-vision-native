/**
 * Shared PRESENTATION ONLY controls. Series and Movies use the same
 * CSS variables, never each other's media, provider or queue settings.
 * -1 = follow the current density/sidebar preset; 0 = genuine zero px.
 * The same server-side limits are validated in UiSettingsController.
 */
export const uiSpacingOptions = [
  {
    key: 'tableCellPadding',
    label: 'Table Cell Padding',
    description: 'Space inside table cells and their headers.',
    variable: '--mv-table-cell-padding',
    max: 32,
    preset: [8, 5, 3],
  },
  {
    key: 'pageBodyPadding',
    label: 'Page Padding',
    description: 'Space around page content on desktop and tablets.',
    variable: '--mv-page-body-padding',
    max: 64,
    preset: [16, 12, 8],
  },
  {
    key: 'mobilePagePadding',
    label: 'Mobile Page Padding',
    description: 'Separate page margins for narrow screens.',
    variable: '--mv-page-mobile-padding',
    max: 40,
    preset: [10, 8, 6],
  },
  {
    key: 'controlHorizontalPadding',
    label: 'Input Padding',
    description: 'Left and right space inside buttons, inputs and selectors.',
    variable: '--mv-control-horizontal-padding',
    max: 40,
    preset: [16, 10, 8],
  },
  {
    key: 'toolbarHorizontalPadding',
    label: 'Toolbar Padding',
    description: 'Horizontal padding at the edge of page toolbars.',
    variable: '--mv-toolbar-horizontal-padding',
    max: 64,
    preset: [20, 14, 10],
  },
  {
    key: 'footerPadding',
    label: 'Footer Padding',
    description: 'Space within page footers and their action bars.',
    variable: '--mv-footer-padding',
    max: 64,
    preset: [20, 14, 10],
  },
  {
    key: 'formRowSpacing',
    label: 'Form Row Spacing',
    description: 'Vertical gap between settings and form rows.',
    variable: '--mv-form-row-spacing',
    max: 64,
    preset: [20, 14, 10],
  },
  {
    key: 'posterGridGap',
    label: 'Poster Grid Gap',
    description: 'Spacing between poster cards in Series and Movies.',
    variable: '--mv-poster-grid-gap',
    max: 48,
    preset: [20, 12, 6],
  },
  {
    key: 'sidebarLinkVerticalPadding',
    label: 'Sidebar Padding',
    description: 'Vertical padding for top-level navigation links.',
    variable: '--mv-sidebar-link-vertical-padding',
    max: 24,
    preset: [7, 7, 7],
    sidebarPreset: [7, 4, 2],
  },
  {
    key: 'sidebarChildVerticalPadding',
    label: 'Sidebar Submenu Padding',
    description: 'Vertical padding for second-level navigation.',
    variable: '--mv-sidebar-child-vertical-padding',
    max: 24,
    preset: [6, 6, 6],
    sidebarPreset: [6, 3, 1],
  },
  {
    key: 'sidebarGrandchildVerticalPadding',
    label: 'Sidebar Nested Padding',
    description: 'Vertical padding for third-level navigation.',
    variable: '--mv-sidebar-grandchild-vertical-padding',
    max: 24,
    preset: [5, 5, 5],
    sidebarPreset: [5, 3, 1],
  },
] as const;

export type UiSpacingOption = (typeof uiSpacingOptions)[number];
export type UiSpacingKey = UiSpacingOption['key'];
export type UiSpacingSettings = Record<UiSpacingKey, number>;

type UiSpacingValues = Partial<UiSpacingSettings>;
type UiDensity = 'comfortable' | 'compact' | 'ultraCompact';
type UiSidebarDensity = 'normal' | 'compact' | 'ultraCompact';

export function getPresetUiSpacing(
  option: UiSpacingOption,
  density: UiDensity = 'comfortable',
  sidebarSpacing: UiSidebarDensity = 'normal'
): number {
  if ('sidebarPreset' in option) {
    let sidebarIndex = 0;

    if (sidebarSpacing === 'compact') {
      sidebarIndex = 1;
    } else if (sidebarSpacing === 'ultraCompact') {
      sidebarIndex = 2;
    }

    return option.sidebarPreset[sidebarIndex];
  }

  let index = 0;

  if (density === 'compact') {
    index = 1;
  } else if (density === 'ultraCompact') {
    index = 2;
  }

  return option.preset[index];
}

export function validUiSpacingValue(
  value: unknown,
  maximum: number
): value is number {
  return (
    typeof value === 'number' &&
    Number.isInteger(value) &&
    value >= 0 &&
    value <= maximum
  );
}

interface CssStyleTarget {
  setProperty(property: string, value: string): void;
  removeProperty(property: string): void;
}

/**
 * All overrides are bounded numeric pixels, never arbitrary CSS strings.
 * Calling with saved values on UI Settings teardown restores the persisted
 * presentation and prevents an unsaved preview from leaking to other pages.
 */
export function applyUiSpacingOverrides(
  style: CssStyleTarget,
  settings: UiSpacingValues
): void {
  for (const option of uiSpacingOptions) {
    const value = settings[option.key];

    if (validUiSpacingValue(value, option.max)) {
      style.setProperty(option.variable, `${value}px`);
    } else {
      style.removeProperty(option.variable);
    }
  }
}
