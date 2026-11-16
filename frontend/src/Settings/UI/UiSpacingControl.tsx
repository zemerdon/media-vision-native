import React, { ChangeEvent, useCallback } from 'react';
import {
  getPresetUiSpacing,
  UiSpacingKey,
  UiSpacingOption,
  validUiSpacingValue,
} from './uiSpacing';
import { UiSettingsModel } from './useUiSettings';
import styles from './UiSpacingControl.css';

interface Props {
  option: UiSpacingOption;
  value: number;
  density: UiSettingsModel['layoutDensity'];
  sidebarSpacing: UiSettingsModel['sidebarSpacing'];
  onChange: (key: UiSpacingKey, value: number) => void;
}

function UiSpacingControl({
  option,
  value,
  density,
  sidebarSpacing,
  onChange,
}: Props) {
  const preset = getPresetUiSpacing(option, density, sidebarSpacing);
  const isCustom = validUiSpacingValue(value, option.max);

  const handleChange = useCallback(
    (event: ChangeEvent<HTMLInputElement>) => {
      const text = event.target.value;

      if (text === '') {
        onChange(option.key, -1);
        return;
      }

      const next = Number(text);

      if (Number.isFinite(next)) {
        onChange(
          option.key,
          Math.max(0, Math.min(option.max, Math.round(next)))
        );
      }
    },
    [onChange, option.key, option.max]
  );

  const handleReset = useCallback(() => {
    onChange(option.key, -1);
  }, [onChange, option.key]);

  return (
    <div className={styles.control}>
      <div className={styles.heading}>
        <label className={styles.label} htmlFor={`uiSpacing-${option.key}`}>
          {option.label}
        </label>
        <span className={styles.value} aria-live="off">
          {isCustom ? `${value}px` : `Preset · ${preset}px`}
        </span>
      </div>
      <div className={styles.inputRow}>
        <input
          className={styles.slider}
          id={`uiSpacing-${option.key}`}
          name={option.key}
          type="range"
          min={0}
          max={option.max}
          step={1}
          value={isCustom ? value : preset}
          aria-label={`${option.label} in pixels`}
          aria-valuetext={
            isCustom ? `${value} pixels` : `Density preset ${preset} pixels`
          }
          onChange={handleChange}
        />
        <input
          className={styles.number}
          name={`${option.key}-pixels`}
          type="number"
          min={0}
          max={option.max}
          step={1}
          value={isCustom ? value : ''}
          placeholder={String(preset)}
          title="Exact spacing in pixels. Clear to use the density preset."
          aria-label={`${option.label} exact pixels`}
          onChange={handleChange}
        />
        <button
          type="button"
          className={styles.reset}
          disabled={!isCustom}
          title={`Follow the density or sidebar preset for ${option.label}`}
          onClick={handleReset}
        >
          Use preset
        </button>
      </div>
      <p className={styles.description}>{option.description}</p>
    </div>
  );
}

export default UiSpacingControl;
