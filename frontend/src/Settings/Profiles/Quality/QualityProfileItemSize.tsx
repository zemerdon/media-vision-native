import React, { HTMLProps, useCallback, useState } from 'react';
import ReactSlider from 'react-slider';
import FormInputHelpText from 'Components/Form/FormInputHelpText';
import NumberInput from 'Components/Form/NumberInput';
import Label from 'Components/Label';
import Popover from 'Components/Tooltip/Popover';
import { kinds, tooltipPositions } from 'Helpers/Props';
import QualityDefinitionLimits from 'Settings/Quality/Definition/QualityDefinitionLimits';
import { InputChanged } from 'typings/inputs';
import { Failure } from 'typings/pending';
import formatBytes from 'Utilities/Number/formatBytes';
import roundNumber from 'Utilities/Number/roundNumber';
import translate from 'Utilities/String/translate';
import { emptyItemFailures, ItemFailures } from './qualityProfileItemFailures';
import styles from './QualityProfileItemSize.css';

const MIN = 0;
const MAX = 400;
const STEP_SIZE = 0.1;
const MIN_DISTANCE = 3;
const SLIDER_MAX = roundNumber(Math.pow(MAX, 1 / 1.1));
const SLIDER_PREFERRED_DEFAULT = SLIDER_MAX - MIN_DISTANCE;

interface SizeProps {
  minSize: number | null;
  preferredSize: number | null;
  maxSize: number | null;
}

export interface SizeChanged extends SizeProps {
  qualityId: number;
}

export interface QualityProfileItemSizeProps {
  id: number;
  minSize: number | null;
  preferredSize: number | null;
  maxSize: number | null;
  failures?: ItemFailures;
  onSizeChange: (props: SizeChanged) => void;
}

function trackRenderer(props: HTMLProps<HTMLDivElement>) {
  return <div {...props} className={styles.track} />;
}

function thumbRenderer(props: HTMLProps<HTMLDivElement>) {
  return <div {...props} className={styles.thumb} />;
}

function getSliderValue(value: number | null, defaultValue: number): number {
  const sliderValue =
    value != null && value > 0 ? Math.pow(value, 1 / 1.1) : defaultValue;

  return roundNumber(sliderValue);
}

function renderFailures(failures: Failure[], isError: boolean) {
  return failures.map((failure, index) => {
    return (
      <FormInputHelpText
        key={`${isError ? 'error' : 'warning'}-${index}`}
        text={failure.message}
        isError={isError}
        isWarning={!isError}
        isCheckInput={false}
      />
    );
  });
}

export default function QualityProfileItemSize({
  id,
  minSize,
  maxSize,
  preferredSize,
  failures = emptyItemFailures(),
  onSizeChange,
}: QualityProfileItemSizeProps) {
  const [sizes, setSizes] = useState<SizeProps>({
    minSize: getSliderValue(minSize, MIN),
    preferredSize: getSliderValue(preferredSize, SLIDER_PREFERRED_DEFAULT),
    maxSize: getSliderValue(maxSize, SLIDER_MAX),
  });

  const handleSliderChange = useCallback(
    ([sliderMinSize, sliderPreferredSize, sliderMaxSize]: [
      number,
      number,
      number
    ]) => {
      setSizes({
        minSize: sliderMinSize,
        preferredSize: sliderPreferredSize,
        maxSize: sliderMaxSize,
      });

      onSizeChange?.({
        qualityId: id,
        minSize: roundNumber(Math.pow(sliderMinSize, 1.1)),
        preferredSize:
          sliderPreferredSize === SLIDER_PREFERRED_DEFAULT
            ? null
            : roundNumber(Math.pow(sliderPreferredSize, 1.1)),
        maxSize:
          sliderMaxSize === SLIDER_MAX
            ? null
            : roundNumber(Math.pow(sliderMaxSize, 1.1)),
      });
    },
    [id, setSizes, onSizeChange]
  );

  // Number inputs use actual MiB/min values. Slider state uses a nonlinear
  // position scale, so never copy its coordinates into persisted quality sizes.
  const handleNumberSizeChange = useCallback(
    (changed: Partial<SizeProps>) => {
      const nextSizes = { minSize, preferredSize, maxSize, ...changed };

      setSizes({
        minSize: getSliderValue(nextSizes.minSize, MIN),
        preferredSize: getSliderValue(
          nextSizes.preferredSize,
          SLIDER_PREFERRED_DEFAULT
        ),
        maxSize: getSliderValue(nextSizes.maxSize, SLIDER_MAX),
      });

      onSizeChange({
        qualityId: id,
        ...nextSizes,
      });
    },
    [id, minSize, preferredSize, maxSize, onSizeChange]
  );

  const handleMinSizeChange = useCallback(
    ({ value }: InputChanged<number>) => {
      // NumberInput emits onChange on blur even when its text was untouched.
      if (value !== (minSize ?? MIN)) {
        handleNumberSizeChange({ minSize: value });
      }
    },
    [minSize, handleNumberSizeChange]
  );

  const handlePreferredSizeChange = useCallback(
    ({ value }: InputChanged<number>) => {
      // The displayed fallback for an unlimited preferred size is not data.
      if (value !== (preferredSize ?? MAX - 5)) {
        handleNumberSizeChange({ preferredSize: value });
      }
    },
    [preferredSize, handleNumberSizeChange]
  );

  const handleMaxSizeChange = useCallback(
    ({ value }: InputChanged<number>) => {
      // Do not turn an unlimited/null maximum into 400 just by tabbing away.
      if (value !== (maxSize ?? MAX)) {
        handleNumberSizeChange({ maxSize: value });
      }
    },
    [maxSize, handleNumberSizeChange]
  );

  const handleAfterSliderChange = useCallback(() => {
    setSizes({
      minSize: getSliderValue(minSize, MIN),
      maxSize: getSliderValue(maxSize, SLIDER_MAX),
      preferredSize: getSliderValue(preferredSize, SLIDER_PREFERRED_DEFAULT),
    });
  }, [minSize, maxSize, preferredSize, setSizes]);

  const minBytes = (minSize ?? 0) * 1024 * 1024;
  const minSixty = `${formatBytes(minBytes * 60)}/${translate(
    'HourShorthand'
  )}`;

  const preferredBytes = (preferredSize ?? 0) * 1024 * 1024;
  const preferredSixty = preferredBytes
    ? `${formatBytes(preferredBytes * 60)}/${translate('HourShorthand')}`
    : translate('Unlimited');

  const maxBytes = maxSize == null ? null : maxSize * 1024 * 1024;
  const maxSixty = maxBytes
    ? `${formatBytes(maxBytes * 60)}/${translate('HourShorthand')}`
    : translate('Unlimited');

  const allFailures = [
    ...failures.errors.minSize,
    ...failures.errors.preferredSize,
    ...failures.errors.maxSize,
    ...failures.warnings.minSize,
    ...failures.warnings.preferredSize,
    ...failures.warnings.maxSize,
  ];

  return (
    <div className={styles.sizeLimit}>
      {/* eslint-disable-next-line @typescript-eslint/ban-ts-comment */}
      {/* @ts-ignore React version mismatch */}
      <ReactSlider
        className={styles.slider}
        min={MIN}
        max={SLIDER_MAX}
        step={STEP_SIZE}
        minDistance={3}
        value={[sizes.minSize, sizes.preferredSize, sizes.maxSize]}
        withTracks={true}
        // eslint-disable-next-line @typescript-eslint/ban-ts-comment
        // @ts-ignore allowCross is still available in the version currently used
        allowCross={false}
        snapDragDisabled={true}
        pearling={true}
        renderThumb={thumbRenderer}
        renderTrack={trackRenderer}
        onChange={handleSliderChange}
        onAfterChange={handleAfterSliderChange}
      />

      <div className={styles.sizes}>
        <div>
          <Popover
            anchor={<Label kind={kinds.INFO}>{minSixty}</Label>}
            title={translate('MinimumLimits')}
            body={
              <QualityDefinitionLimits
                bytes={minBytes}
                message={translate('NoMinimumForAnyRuntime')}
              />
            }
            position={tooltipPositions.BOTTOM}
          />
        </div>

        <div>
          <Popover
            anchor={<Label kind={kinds.SUCCESS}>{preferredSixty}</Label>}
            title={translate('PreferredSize')}
            body={
              <QualityDefinitionLimits
                bytes={preferredBytes}
                message={translate('NoLimitForAnyRuntime')}
              />
            }
            position={tooltipPositions.BOTTOM}
          />
        </div>

        <div>
          <Popover
            anchor={<Label kind={kinds.WARNING}>{maxSixty}</Label>}
            title={translate('MaximumLimits')}
            body={
              <QualityDefinitionLimits
                bytes={maxBytes ?? 0}
                message={translate('NoLimitForAnyRuntime')}
              />
            }
            position={tooltipPositions.BOTTOM}
          />
        </div>
      </div>

      <div className={styles.megabytesPerMinuteContainer}>
        <div className={styles.megabytesPerMinute}>
          <NumberInput
            className={styles.sizeInput}
            name={`${id}.min`}
            value={minSize ?? MIN}
            min={MIN}
            max={preferredSize ? preferredSize - 5 : MAX - 5}
            step={0.1}
            isFloat={true}
            // @ts-expect-error - Typings are too loose
            onChange={handleMinSizeChange}
          />
          <Label kind={kinds.INFO}>
            {translate('Minimum')} MiB/
            {translate('MinuteShorthand')}
          </Label>
        </div>

        <div className={styles.megabytesPerMinute}>
          <NumberInput
            className={styles.sizeInput}
            name={`${id}.preferred`}
            value={preferredSize ?? MAX - 5}
            min={MIN}
            max={maxSize ? maxSize - 5 : MAX - 5}
            step={0.1}
            isFloat={true}
            // @ts-expect-error - Typings are too loose
            onChange={handlePreferredSizeChange}
          />

          <Label kind={kinds.SUCCESS}>
            {translate('Preferred')} MiB/
            {translate('MinuteShorthand')}
          </Label>
        </div>

        <div className={styles.megabytesPerMinute}>
          <NumberInput
            className={styles.sizeInput}
            name={`${id}.max`}
            value={maxSize ?? MAX}
            min={(preferredSize ?? 0) + STEP_SIZE}
            max={MAX}
            step={0.1}
            isFloat={true}
            // @ts-expect-error - Typings are too loose
            onChange={handleMaxSizeChange}
          />

          <Label kind={kinds.WARNING}>
            {translate('Maximum')} MiB/
            {translate('MinuteShorthand')}
          </Label>
        </div>
      </div>

      {allFailures.length > 0 ? (
        <div className={styles.failures}>
          {renderFailures(failures.errors.minSize, true)}
          {renderFailures(failures.errors.preferredSize, true)}
          {renderFailures(failures.errors.maxSize, true)}
          {renderFailures(failures.warnings.minSize, false)}
          {renderFailures(failures.warnings.preferredSize, false)}
          {renderFailures(failures.warnings.maxSize, false)}
        </div>
      ) : null}
    </div>
  );
}
