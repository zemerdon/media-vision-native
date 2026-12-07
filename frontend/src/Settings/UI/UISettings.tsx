/* eslint-disable react/jsx-no-bind -- Existing controls require local preview and option callbacks. */
import moment from 'moment-timezone';
import React, { useCallback, useEffect, useMemo, useState } from 'react';
import Alert from 'Components/Alert';
import FieldSet from 'Components/FieldSet';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import { EnhancedSelectInputValue } from 'Components/Form/Select/EnhancedSelectInput';
import Button from 'Components/Link/Button';
import 'Components/NeonAction.css';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PowerMenuIcon from 'Components/Page/Header/PowerMenuIcon';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import { icons, inputTypes, kinds } from 'Helpers/Props';
import { useFilteredLanguages } from 'Language/useLanguages';
import SettingsToolbar from 'Settings/SettingsToolbar';
import themes from 'Styles/Themes';
import formAlignment from 'System/Shared/OpticalFormAlignment.css';
import { InputChanged } from 'typings/inputs';
import timeZoneOptions from 'Utilities/Date/timeZoneOptions';
import titleCase from 'Utilities/String/titleCase';
import translate from 'Utilities/String/translate';
import {
  applySidebarHeadingStyles,
  SIDEBAR_HEADING_FONTS,
  SIDEBAR_HEADING_SIZES,
  SIDEBAR_HEADINGS,
} from './sidebarHeadingStyles';
import {
  normalisePowerStyle,
  POWER_ICON_OPTIONS,
  setBrandingPreview,
} from './uiBranding';
import {
  applyUiSpacingOverrides,
  UiSpacingKey,
  uiSpacingOptions,
} from './uiSpacing';
import UiSpacingControl from './UiSpacingControl';
import {
  UiSettingsModel,
  useManageUiSettings,
  useUiSettingsValues,
} from './useUiSettings';
import styles from './UISettings.css';

const createDateFormatOption = (format: string) => ({
  key: format,
  get value() {
    return moment('2014-03-25').format(format);
  },
  hint: format,
});

const shortDateFormatOptions: EnhancedSelectInputValue<string>[] = [
  createDateFormatOption('MMM D YYYY'),
  createDateFormatOption('DD MMM YYYY'),
  createDateFormatOption('MM/D/YYYY'),
  createDateFormatOption('MM/DD/YYYY'),
  createDateFormatOption('DD/MM/YYYY'),
  createDateFormatOption('YYYY-MM-DD'),
];

const longDateFormatOptions: EnhancedSelectInputValue<string>[] = [
  createDateFormatOption('dddd, MMMM D YYYY'),
  createDateFormatOption('dddd, D MMMM YYYY'),
];

export const timeFormatOptions: EnhancedSelectInputValue<string>[] = [
  { key: 'h(:mm)a', value: '5pm/5:30pm' },
  { key: 'HH:mm', value: '17:00/17:30' },
];

const layoutDensityOptions: EnhancedSelectInputValue<string>[] = [
  { key: 'comfortable', value: 'Comfortable' },
  { key: 'compact', value: 'Compact' },
  { key: 'ultraCompact', value: 'Ultra Compact' },
];

const uiFontSizeOptions: EnhancedSelectInputValue<string>[] = [
  { key: 'small', value: 'Small' },
  { key: 'normal', value: 'Normal' },
  { key: 'large', value: 'Large' },
];

const sidebarSpacingOptions: EnhancedSelectInputValue<string>[] = [
  { key: 'normal', value: 'Normal' },
  { key: 'compact', value: 'Compact' },
  { key: 'ultraCompact', value: 'Ultra Compact' },
];

// Factory defaults match UiSettingsResource and ConfigService. Reset only
// edits the current page draft; it is not persisted until Save Changes.
const UI_DEFAULTS: Partial<UiSettingsModel> = {
  shortDateFormat: 'MMM D YYYY',
  longDateFormat: 'dddd, MMMM D YYYY',
  timeFormat: 'h(:mm)a',
  timeZone: '',
  showRelativeDates: true,
  theme: 'auto',
  enableColorImpairedMode: false,
  uiLanguage: 1,
  customAppName: '',
  customAppWordColors: '#e7f4ff,#64d1ff',
  customAppNameFontSize: '18',
  headerPowerIconStyle: 'neonGreen',
  layoutDensity: 'comfortable',
  uiFontSize: 'normal',
  sidebarSpacing: 'normal',
  reduceMotion: false,
  showTableBorders: true,
  sidebarSeriesHeadingFont: 'inherit',
  sidebarSeriesHeadingColor: '#c9dff7',
  sidebarSeriesHeadingSize: 'inherit',
  sidebarMoviesHeadingFont: 'inherit',
  sidebarMoviesHeadingColor: '#c9dff7',
  sidebarMoviesHeadingSize: 'inherit',
  sidebarSystemHeadingFont: 'inherit',
  sidebarSystemHeadingColor: '#c9dff7',
  sidebarSystemHeadingSize: 'inherit',
  sidebarSeriesSubmenuSize: 'inherit',
  sidebarMoviesSubmenuSize: 'inherit',
  sidebarMvApiSubmenuSize: 'inherit',
  sidebarSystemSubmenuSize: 'inherit',
  sidebarMvApiHeadingFont: 'inherit',
  sidebarMvApiHeadingColor: '#c9dff7',
  sidebarMvApiHeadingSize: 'inherit',
  optimizationActivityRows: 20,
  optimizationActivityHeight: 340,
  mvApiActivityRows: 250,
  mvApiActivityHeight: 340,
};

function UISettings() {
  const [isResetConfirmOpen, setIsResetConfirmOpen] = useState(false);

  const {
    data: languageItems = [],
    isFetching: isLanguagesFetching,
    isFetched: isLanguagesPopulated,
    error: languagesError,
  } = useFilteredLanguages({
    Any: true,
    Original: true,
    Unknown: true,
  });

  const {
    isFetching: isSettingsFetching,
    isFetched: isSettingsPopulated,
    error: settingsError,
    hasPendingChanges,
    hasSettings,
    settings,
    isSaving,
    validationErrors,
    validationWarnings,
    saveSettings,
    updateSetting,
  } = useManageUiSettings();

  const savedSettings = useUiSettingsValues();
  const isFetching = isLanguagesFetching || isSettingsFetching;
  const isPopulated = isLanguagesPopulated && isSettingsPopulated;
  const error = languagesError || settingsError;

  const languages = useMemo(() => {
    return languageItems.map((item) => {
      return {
        key: item.id,
        value: item.name,
      };
    });
  }, [languageItems]);

  const themeOptions = Object.keys(themes).map((theme) => ({
    key: theme,
    value: titleCase(theme),
  }));

  const handleInputChange = useCallback(
    (change: InputChanged) => {
      // @ts-expect-error name needs to be keyof UiSettingsModel
      updateSetting(change.name, change.value);
    },
    [updateSetting]
  );

  const handleSpacingChange = useCallback(
    (key: UiSpacingKey, value: number) => {
      updateSetting(key, value);
    },
    [updateSetting]
  );

  const spacingValues = useMemo(
    () =>
      Object.fromEntries(
        uiSpacingOptions.map((option) => [
          option.key,
          settings[option.key]?.value ?? -1,
        ])
      ),
    [settings]
  );

  // Preview unsaved changes immediately. On navigation away, restore
  // the last saved global UI layout instead of leaking draft changes.
  useEffect(() => {
    if (!hasSettings || !isPopulated || error) {
      return undefined;
    }

    const style = document.documentElement.style;
    applyUiSpacingOverrides(style, spacingValues);

    return () => {
      applyUiSpacingOverrides(style, savedSettings);
    };
  }, [hasSettings, isPopulated, error, savedSettings, spacingValues]);

  useEffect(() => {
    if (!hasSettings || !isPopulated || error) {
      return undefined;
    }

    setBrandingPreview({
      name: settings.customAppName?.value ?? '',
      wordColors: settings.customAppWordColors?.value ?? '#e7f4ff,#64d1ff',
      fontSize: settings.customAppNameFontSize?.value ?? '18',
      icon: normalisePowerStyle(settings.headerPowerIconStyle?.value),
    });

    return () => setBrandingPreview(null);
  }, [
    error,
    hasSettings,
    isPopulated,
    settings.customAppName?.value,
    settings.customAppWordColors?.value,
    settings.customAppNameFontSize?.value,
    settings.headerPowerIconStyle?.value,
  ]);

  // Draft font/colour choices preview immediately in the actual sidebar.
  // The cleanup restores saved values if the user navigates away without Save.
  useEffect(() => {
    if (!hasSettings || !isPopulated || error) {
      return undefined;
    }

    const style = document.documentElement.style;
    const draft = Object.fromEntries(
      SIDEBAR_HEADINGS.flatMap((section) => [
        [
          `sidebar${section}HeadingFont`,
          settings[`sidebar${section}HeadingFont`]?.value,
        ],
        [
          `sidebar${section}HeadingColor`,
          settings[`sidebar${section}HeadingColor`]?.value,
        ],
        [
          `sidebar${section}HeadingSize`,
          settings[`sidebar${section}HeadingSize`]?.value,
        ],
        [
          `sidebar${section}SubmenuSize`,
          settings[`sidebar${section}SubmenuSize`]?.value,
        ],
      ])
    );
    applySidebarHeadingStyles(style, draft);

    return () => applySidebarHeadingStyles(style, savedSettings);
  }, [
    error,
    hasSettings,
    isPopulated,
    savedSettings,
    settings.sidebarSeriesHeadingFont?.value,
    settings.sidebarSeriesHeadingColor?.value,
    settings.sidebarSeriesHeadingSize?.value,
    settings.sidebarMoviesHeadingFont?.value,
    settings.sidebarMoviesHeadingColor?.value,
    settings.sidebarMoviesHeadingSize?.value,
    settings.sidebarSystemHeadingFont?.value,
    settings.sidebarSystemHeadingColor?.value,
    settings.sidebarMvApiHeadingFont?.value,
    settings.sidebarMvApiHeadingColor?.value,
    settings.sidebarMvApiHeadingSize?.value,
    settings.sidebarSystemHeadingSize?.value,
    settings.sidebarSeriesSubmenuSize?.value,
    settings.sidebarMoviesSubmenuSize?.value,
    settings.sidebarMvApiSubmenuSize?.value,
    settings.sidebarSystemSubmenuSize?.value,
    settings,
  ]);

  const handleResetBrand = useCallback(() => {
    updateSetting('customAppName', '');
    updateSetting('customAppWordColors', '#e7f4ff,#64d1ff');
    updateSetting('customAppNameFontSize', '18');
  }, [updateSetting]);

  const brandWords = (settings.customAppName?.value?.trim() || 'Media Vision')
    .split(/\s+/)
    .slice(0, 7);
  const brandColors = (
    settings.customAppWordColors?.value || '#e7f4ff,#64d1ff'
  ).split(',');

  const updateBrandWord = (index: number, word: string) => {
    const next = [...brandWords];
    next[index] = word.replace(/\s+/g, '').slice(0, 20);
    const name = next.filter(Boolean).join(' ').slice(0, 48);
    updateSetting('customAppName', name === 'Media Vision' ? '' : name);
  };

  const updateBrandColor = (index: number, color: string) => {
    if (!/^#[0-9a-fA-F]{6}$/.test(color)) return;
    const next = Array.from(
      { length: Math.max(index + 1, brandColors.length) },
      (_, slot) => brandColors[slot] || (slot === 1 ? '#64d1ff' : '#e7f4ff')
    );
    next[index] = color.toLowerCase();
    updateSetting('customAppWordColors', next.join(','));
  };

  const handleConfirmResetDefaults = useCallback(() => {
    for (const [key, value] of Object.entries(UI_DEFAULTS)) {
      updateSetting(key as keyof UiSettingsModel, value as never);
    }

    for (const option of uiSpacingOptions) {
      updateSetting(option.key, -1);
    }

    setIsResetConfirmOpen(false);
  }, [updateSetting]);

  const handleSavePress = useCallback(() => {
    saveSettings();
  }, [saveSettings]);

  return (
    <PageContent title={translate('UiSettings')}>
      <SettingsToolbar
        hasPendingChanges={hasPendingChanges}
        isSaving={isSaving}
        additionalButtons={
          <>
            <PageToolbarSeparator />
            <PageToolbarButton
              label="Reset to Defaults"
              iconName={icons.RESTORE}
              isDisabled={!hasSettings || isSaving}
              onPress={() => setIsResetConfirmOpen(true)}
            />
          </>
        }
        onSavePress={handleSavePress}
      />

      <PageContentBody>
        {isFetching && isPopulated ? <LoadingIndicator /> : null}

        {!isFetching && error ? (
          <Alert kind={kinds.DANGER}>{translate('UiSettingsLoadError')}</Alert>
        ) : null}

        {hasSettings && isPopulated && !error ? (
          <Form
            className={formAlignment.ui}
            id="uiSettings"
            validationErrors={validationErrors}
            validationWarnings={validationWarnings}
          >
            <FieldSet legend={translate('Dates')}>
              <FormGroup>
                <FormLabel>{translate('ShortDateFormat')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="shortDateFormat"
                  values={shortDateFormatOptions}
                  onChange={handleInputChange}
                  {...settings.shortDateFormat}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>{translate('LongDateFormat')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="longDateFormat"
                  values={longDateFormatOptions}
                  onChange={handleInputChange}
                  {...settings.longDateFormat}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>{translate('TimeFormat')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="timeFormat"
                  values={timeFormatOptions}
                  onChange={handleInputChange}
                  {...settings.timeFormat}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>{translate('TimeZone')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="timeZone"
                  values={timeZoneOptions}
                  onChange={handleInputChange}
                  {...settings.timeZone}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>{translate('ShowRelativeDates')}</FormLabel>
                <FormInputGroup
                  type={inputTypes.CHECK}
                  name="showRelativeDates"
                  helpText={translate('ShowRelativeDatesHelpText')}
                  onChange={handleInputChange}
                  {...settings.showRelativeDates}
                />
              </FormGroup>
            </FieldSet>

            <FieldSet legend={translate('Style')}>
              <FormGroup>
                <FormLabel>{translate('Theme')}</FormLabel>
                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="theme"
                  helpText={translate('ThemeHelpText')}
                  values={themeOptions}
                  onChange={handleInputChange}
                  {...settings.theme}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>{translate('EnableColorImpairedMode')}</FormLabel>
                <FormInputGroup
                  type={inputTypes.CHECK}
                  name="enableColorImpairedMode"
                  helpText={translate('EnableColorImpairedModeHelpText')}
                  onChange={handleInputChange}
                  {...settings.enableColorImpairedMode}
                />
              </FormGroup>
            </FieldSet>

            <FieldSet legend="Application Branding">
              <FormGroup>
                <FormLabel name="mvCustomApplicationName">
                  Custom Application Name
                </FormLabel>
                <div className={styles.brandingControl}>
                  <FormInputGroup
                    type={inputTypes.TEXT}
                    name="customAppName"
                    inputId="mvCustomApplicationName"
                    placeholder="Media #e7f4ff Vision #64d1ff"
                    helpText="Change the name (48 characters maximum). The placeholder shows the default word colours. Adjust up to seven word colours below; this never renames the API or update source."
                    onChange={handleInputChange}
                    {...settings.customAppName}
                  />
                  <Button
                    className={`${styles.brandReset} mv-neon-action`}
                    onPress={handleResetBrand}
                  >
                    Restore Media Vision
                  </Button>
                </div>
              </FormGroup>
              <div className={styles.brandWordEditor}>
                <div className={styles.brandWordEditorTitle}>
                  Header title words and colours (up to seven)
                </div>
                <div className={styles.brandWordGrid}>
                  {Array.from({ length: 7 }, (_, index) => {
                    const color =
                      brandColors[index] ||
                      (index === 1 ? '#64d1ff' : '#e7f4ff');
                    return (
                      <div key={index} className={styles.brandWordSlot}>
                        <label htmlFor={`mvBrandWord${index}`}>
                          Word {index + 1}
                        </label>
                        <input
                          id={`mvBrandWord${index}`}
                          type="text"
                          aria-label={`Branding word ${index + 1}`}
                          value={brandWords[index] || ''}
                          maxLength={20}
                          placeholder={
                            ['Media', 'Vision'][index] || 'Optional word'
                          }
                          onChange={(event) =>
                            updateBrandWord(index, event.target.value)
                          }
                        />
                        <label htmlFor={`mvBrandColor${index}`}>Colour</label>
                        <div className={styles.brandColorRow}>
                          <input
                            type="color"
                            id={`mvBrandColor${index}`}
                            aria-label={`Branding word ${index + 1} colour`}
                            value={
                              /^#[0-9a-fA-F]{6}$/.test(color)
                                ? color
                                : '#e7f4ff'
                            }
                            onChange={(event) =>
                              updateBrandColor(index, event.target.value)
                            }
                          />
                          <code>{color}</code>
                        </div>
                      </div>
                    );
                  })}
                </div>
                <p className={styles.brandHint}>
                  Default: Media #e7f4ff · Vision #64d1ff. Colour changes
                  preview in the header; press Save Changes to keep them.
                </p>
              </div>
              <FormGroup>
                <FormLabel>Application Name Font Size</FormLabel>
                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="customAppNameFontSize"
                  values={[14, 16, 18, 20, 22, 24, 26].map((size) => ({
                    key: String(size),
                    value: `${size} px`,
                  }))}
                  onChange={handleInputChange}
                  {...settings.customAppNameFontSize}
                />
              </FormGroup>
              <FormGroup>
                <FormLabel>Top-Right Power Menu Icon</FormLabel>
                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="headerPowerIconStyle"
                  values={[...POWER_ICON_OPTIONS]}
                  helpText="Choose a neon icon style. This always opens the existing menu; clicking the icon does not shut down Media Vision."
                  onChange={handleInputChange}
                  {...settings.headerPowerIconStyle}
                />
              </FormGroup>
              <div className={styles.powerPreviewGrid}>
                {POWER_ICON_OPTIONS.map(({ key, value }) => (
                  <div key={key} className={styles.powerPreview} title={value}>
                    <PowerMenuIcon styleName={key} />
                    <span>{value}</span>
                  </div>
                ))}
              </div>
            </FieldSet>

            <FieldSet legend="Layout">
              <FormGroup>
                <FormLabel>Display Density</FormLabel>
                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="layoutDensity"
                  helpText="Comfortable keeps the original spacing. Compact and Ultra Compact fit more rows, forms and controls on screen."
                  values={layoutDensityOptions}
                  onChange={handleInputChange}
                  {...settings.layoutDensity}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>Text Size</FormLabel>
                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="uiFontSize"
                  helpText="Adjust the base text size across both Series and Movies without changing media settings."
                  values={uiFontSizeOptions}
                  onChange={handleInputChange}
                  {...settings.uiFontSize}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>Sidebar Spacing</FormLabel>
                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="sidebarSpacing"
                  helpText="Reduce navigation spacing independently of the display density."
                  values={sidebarSpacingOptions}
                  onChange={handleInputChange}
                  {...settings.sidebarSpacing}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>Show Table Row Dividers</FormLabel>
                <FormInputGroup
                  type={inputTypes.CHECK}
                  name="showTableBorders"
                  helpText="Use separators between rows in the Series and Movies tables."
                  onChange={handleInputChange}
                  {...settings.showTableBorders}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>Reduce Animations</FormLabel>
                <FormInputGroup
                  type={inputTypes.CHECK}
                  name="reduceMotion"
                  helpText="Minimise animation and transitions throughout Media Vision."
                  onChange={handleInputChange}
                  {...settings.reduceMotion}
                />
              </FormGroup>
            </FieldSet>

            <FieldSet legend="Sidebar Heading Appearance">
              <p className={styles.spacingIntroduction}>
                Style each navigation heading and its submenu independently.
                Changes preview immediately; Save preserves them without
                changing Series, Movies or MV API operational settings.
              </p>
              <div className={styles.sidebarHeadingGrid}>
                {SIDEBAR_HEADINGS.map((section) => {
                  const submenuSizeKey =
                    `sidebar${section}SubmenuSize` as const;
                  const sectionLabel = section === 'MvApi' ? 'MV API' : section;
                  const fontKey = `sidebar${section}HeadingFont` as const;
                  const colorKey = `sidebar${section}HeadingColor` as const;
                  const sizeKey = `sidebar${section}HeadingSize` as const;
                  const selectedColor = settings[colorKey]?.value ?? '#c9dff7';
                  const selectedFont = settings[fontKey]?.value ?? 'inherit';
                  const selectedSize = settings[sizeKey]?.value ?? 'inherit';
                  return (
                    <div key={section} className={styles.sidebarHeadingCard}>
                      <div
                        className={styles.sidebarHeadingSample}
                        style={{
                          color: selectedColor,
                          fontSize:
                            selectedSize === 'inherit'
                              ? undefined
                              : `${selectedSize}px`,
                          fontFamily:
                            selectedFont === 'inherit'
                              ? 'inherit'
                              : (
                                  {
                                    system: 'system-ui, sans-serif',
                                    arial: 'Arial, Helvetica, sans-serif',
                                    trebuchet:
                                      '"Trebuchet MS", Arial, sans-serif',
                                    verdana: 'Verdana, Geneva, sans-serif',
                                    georgia:
                                      'Georgia, "Times New Roman", serif',
                                    monospace:
                                      'ui-monospace, Consolas, monospace',
                                  } as Record<string, string>
                                )[selectedFont] ?? 'inherit',
                        }}
                      >
                        {sectionLabel}
                      </div>
                      <FormGroup>
                        <FormLabel>{sectionLabel} heading font</FormLabel>
                        <FormInputGroup
                          type={inputTypes.SELECT}
                          name={fontKey}
                          values={[...SIDEBAR_HEADING_FONTS]}
                          onChange={handleInputChange}
                          {...settings[fontKey]}
                        />
                      </FormGroup>
                      <FormGroup>
                        <FormLabel>{sectionLabel} heading size</FormLabel>
                        <FormInputGroup
                          type={inputTypes.SELECT}
                          name={sizeKey}
                          values={SIDEBAR_HEADING_SIZES}
                          onChange={handleInputChange}
                          {...settings[sizeKey]}
                        />
                      </FormGroup>
                      <FormGroup>
                        <FormLabel>{sectionLabel} submenu font size</FormLabel>
                        <FormInputGroup
                          type={inputTypes.SELECT}
                          name={submenuSizeKey}
                          values={SIDEBAR_HEADING_SIZES}
                          onChange={handleInputChange}
                          {...settings[submenuSizeKey]}
                        />
                      </FormGroup>
                      <label className={styles.sidebarColorPicker}>
                        <span>{sectionLabel} heading colour</span>
                        <span className={styles.sidebarColorControl}>
                          <input
                            type="color"
                            aria-label={`${sectionLabel} heading colour`}
                            value={
                              /^#[0-9a-fA-F]{6}$/.test(selectedColor)
                                ? selectedColor
                                : '#c9dff7'
                            }
                            onChange={(event) =>
                              updateSetting(colorKey, event.target.value)
                            }
                          />
                          <span>{selectedColor}</span>
                        </span>
                      </label>
                    </div>
                  );
                })}
              </div>
            </FieldSet>

            <FieldSet legend="Activity Display">
              <p className={styles.spacingIntroduction}>
                Configure the number of activity entries displayed and the
                height of their scrollable panels. Library Optimizer and MV API
                Lookup Activity use independent display settings. These options
                do not change the underlying history or retention limits.
              </p>
              <FormGroup>
                <FormLabel>Library Optimizer activity entries</FormLabel>
                <FormInputGroup
                  type={inputTypes.NUMBER}
                  name="optimizationActivityRows"
                  min={5}
                  max={500}
                  helpText="Display the most recent 5–500 activity entries. Default 20; the full run history is retained."
                  onChange={handleInputChange}
                  {...settings.optimizationActivityRows}
                />
              </FormGroup>
              <FormGroup>
                <FormLabel>Library Optimizer activity height (px)</FormLabel>
                <FormInputGroup
                  type={inputTypes.NUMBER}
                  name="optimizationActivityHeight"
                  min={160}
                  max={1200}
                  helpText="Height of the scrollable activity list in pixels, 160–1200. Default 340."
                  onChange={handleInputChange}
                  {...settings.optimizationActivityHeight}
                />
              </FormGroup>
              <FormGroup>
                <FormLabel>MV API recent lookup activity entries</FormLabel>
                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="mvApiActivityRows"
                  values={[
                    { key: 50, value: '50' },
                    { key: 100, value: '100' },
                    { key: 250, value: '250 (default)' },
                    { key: 500, value: '500' },
                  ]}
                  helpText="Display the most recent 50, 100, 250 or 500 API requests and failed lookups. The API retains at most 500 of each in memory."
                  onChange={handleInputChange}
                  {...settings.mvApiActivityRows}
                />
              </FormGroup>
              <FormGroup>
                <FormLabel>MV API recent lookup activity height (px)</FormLabel>
                <FormInputGroup
                  type={inputTypes.NUMBER}
                  name="mvApiActivityHeight"
                  min={160}
                  max={1200}
                  helpText="Height of the scrollable Recent lookups table, 160–1200 pixels. Default 340."
                  onChange={handleInputChange}
                  {...settings.mvApiActivityHeight}
                />
              </FormGroup>
            </FieldSet>

            <FieldSet legend="Spacing & Padding">
              <p className={styles.spacingIntroduction}>
                Adjust individual parts of the Media Vision layout in pixels.
                Changes preview immediately across Series and Movies. Save to
                keep them, or leave this page to discard the preview. Use preset
                follows the selected Display Density or Sidebar Spacing. Exact
                0px is supported.
              </p>
              <div className={styles.spacingGrid}>
                {uiSpacingOptions.map((option) => (
                  <UiSpacingControl
                    key={option.key}
                    option={option}
                    value={settings[option.key]?.value ?? -1}
                    density={settings.layoutDensity.value}
                    sidebarSpacing={settings.sidebarSpacing.value}
                    onChange={handleSpacingChange}
                  />
                ))}
              </div>
            </FieldSet>

            <FieldSet legend={translate('Language')}>
              <FormGroup>
                <FormLabel>{translate('UiLanguage')}</FormLabel>
                <FormInputGroup
                  type={inputTypes.LANGUAGE_SELECT}
                  name="uiLanguage"
                  helpText={translate('UiLanguageHelpText')}
                  helpTextWarning={translate('BrowserReloadRequired')}
                  includeOriginal={false}
                  includeUnknown={false}
                  onChange={handleInputChange}
                  {...settings.uiLanguage}
                  errors={
                    languages.some(
                      (language) => language.key === settings.uiLanguage.value
                    )
                      ? settings.uiLanguage.errors
                      : [
                          ...settings.uiLanguage.errors,
                          { message: translate('InvalidUILanguage') },
                        ]
                  }
                />
              </FormGroup>
            </FieldSet>
          </Form>
        ) : null}
      </PageContentBody>
      <ConfirmModal
        isOpen={isResetConfirmOpen}
        kind="warning"
        title="Reset UI settings to defaults?"
        message="This resets the draft values on System → UI, including branding, dates, language, layout, headings and activity display. Nothing is changed on the server until you press Save Changes. Series and Movies operational settings are never reset."
        confirmLabel="Reset UI Defaults"
        onConfirm={handleConfirmResetDefaults}
        onCancel={() => setIsResetConfirmOpen(false)}
      />
    </PageContent>
  );
}

export default UISettings;
