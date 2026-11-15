import { useCallback } from 'react';
import {
  useManageSettings,
  useSaveSettings,
  useSettings,
} from 'Settings/useSettings';
import { UiSpacingSettings } from './uiSpacing';

export interface UiSettingsModel extends UiSpacingSettings {
  customAppName: string;
  optimizationActivityRows: number;
  optimizationActivityHeight: number;
  headerPowerIconStyle:
    | 'neonBlue'
    | 'neonGradient'
    | 'neonGreen'
    | 'neonAmber'
    | 'glowingButton'
    | 'roundedSquare'
    | 'filledGlow'
    | 'dualRing';
  theme: 'auto' | 'dark' | 'light';
  showRelativeDates: boolean;
  shortDateFormat: string;
  longDateFormat: string;
  timeFormat: string;
  timeZone: string;
  enableColorImpairedMode: boolean;
  uiLanguage: number;
  layoutDensity: 'comfortable' | 'compact' | 'ultraCompact';
  uiFontSize: 'small' | 'normal' | 'large';
  sidebarSpacing: 'normal' | 'compact';
  sidebarSeriesHeadingFont: string;
  sidebarSeriesHeadingColor: string;
  sidebarSeriesHeadingSize: string;
  sidebarMoviesHeadingFont: string;
  sidebarMoviesHeadingColor: string;
  sidebarMoviesHeadingSize: string;
  sidebarSystemHeadingFont: string;
  sidebarSystemHeadingColor: string;
  sidebarSystemHeadingSize: string;

  reduceMotion: boolean;
  showTableBorders: boolean;
}

const PATH = '/settings/ui';

export const useUiSettingsValues = () => {
  const { data } = useSettings<UiSettingsModel>(PATH);

  return data;
};

export const useUiSettings = () => {
  return useSettings<UiSettingsModel>(PATH);
};

export const useManageUiSettings = () => {
  return useManageSettings<UiSettingsModel>(PATH);
};

export const useSaveUiSettings = () => {
  const { data } = useSettings<UiSettingsModel>(PATH);
  const { save } = useSaveSettings<UiSettingsModel>(PATH);

  const saveSettings = useCallback(
    (changes: Partial<UiSettingsModel>) => {
      const updatedSettings = { ...data, ...changes };

      save(updatedSettings);
    },
    [data, save]
  );

  return saveSettings;
};
