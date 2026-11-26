import { useEffect } from 'react';
import { applySidebarHeadingStyles } from 'Settings/UI/sidebarHeadingStyles';
import { applyUiSpacingOverrides } from 'Settings/UI/uiSpacing';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';

const densityOptions = ['comfortable', 'compact', 'ultraCompact'] as const;
const fontOptions = ['small', 'normal', 'large'] as const;
const sidebarOptions = ['normal', 'compact', 'ultraCompact'] as const;

function ApplyUiLayout() {
  const settings = useUiSettingsValues();

  useEffect(() => {
    const root = document.documentElement;
    const density = settings?.layoutDensity;
    const fontSize = settings?.uiFontSize;
    const sidebarSpacing = settings?.sidebarSpacing;

    root.dataset.mvDensity =
      densityOptions.find((option) => option === density) ?? 'comfortable';
    root.dataset.mvFontSize =
      fontOptions.find((option) => option === fontSize) ?? 'normal';
    root.dataset.mvSidebarSpacing =
      sidebarOptions.find((option) => option === sidebarSpacing) ?? 'normal';
    root.dataset.mvTableBorders =
      settings?.showTableBorders === false ? 'hidden' : 'visible';
    root.dataset.mvReduceMotion =
      settings?.reduceMotion === true ? 'true' : 'false';
    applyUiSpacingOverrides(root.style, settings ?? {});
    applySidebarHeadingStyles(root.style, settings);
  }, [
    settings?.layoutDensity,
    settings?.uiFontSize,
    settings?.sidebarSpacing,
    settings?.reduceMotion,
    settings?.showTableBorders,
    settings,
  ]);

  return null;
}

export default ApplyUiLayout;
