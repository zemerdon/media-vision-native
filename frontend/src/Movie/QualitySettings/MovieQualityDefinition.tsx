import React, { HTMLProps, useCallback, useEffect, useState } from 'react';
import ReactSlider from 'react-slider';
import NumberInput, { NumberInputChanged } from 'Components/Form/NumberInput';
import TextInput from 'Components/Form/TextInput';
import Label from 'Components/Label';
import Popover from 'Components/Tooltip/Popover';
import { kinds, tooltipPositions } from 'Helpers/Props';
import QualityDefinitionModel from 'Quality/QualityDefinitionModel';
import styles from 'Settings/Quality/Definition/QualityDefinition.css';
import QualityDefinitionLimits from 'Settings/Quality/Definition/QualityDefinitionLimits';
import { InputChanged } from 'typings/inputs';
import formatBytes from 'Utilities/Number/formatBytes';
import roundNumber from 'Utilities/Number/roundNumber';
import translate from 'Utilities/String/translate';

const MIN = 0;
const MAX = 2000;
const MIN_DISTANCE = 1;

const slider = {
  min: MIN,
  max: roundNumber(Math.pow(MAX, 1 / 1.1)),
  step: 0.1,
};

const preferredSliderDefault = slider.max - 3;

function getValue(inputValue: number) {
  if (inputValue < MIN) {
    return MIN;
  }

  if (inputValue > MAX) {
    return MAX;
  }

  return roundNumber(inputValue);
}

function getSliderValue(value: number | null, defaultValue: number) {
  const sliderValue = value == null ? defaultValue : Math.pow(value, 1 / 1.1);

  return roundNumber(sliderValue);
}

function trackRenderer(props: HTMLProps<HTMLDivElement>) {
  return <div {...props} className={styles.track} />;
}

function thumbRenderer(props: HTMLProps<HTMLDivElement>) {
  return <div {...props} className={styles.thumb} />;
}

interface Props extends QualityDefinitionModel {
  advancedSettings: boolean;
  updateDefinition: <K extends keyof QualityDefinitionModel>(
    id: number,
    key: K,
    value: QualityDefinitionModel[K]
  ) => void;
}

function MovieQualityDefinition({
  id,
  quality,
  title,
  minSize,
  maxSize,
  preferredSize,
  advancedSettings,
  updateDefinition,
}: Props) {
  const [sliderMinSize, setSliderMinSize] = useState(
    getSliderValue(minSize, slider.min)
  );
  const [sliderPreferredSize, setSliderPreferredSize] = useState(
    getSliderValue(preferredSize, preferredSliderDefault)
  );
  const [sliderMaxSize, setSliderMaxSize] = useState(
    getSliderValue(maxSize, slider.max)
  );

  useEffect(() => {
    setSliderMinSize(getSliderValue(minSize, slider.min));
    setSliderPreferredSize(
      getSliderValue(preferredSize, preferredSliderDefault)
    );
    setSliderMaxSize(getSliderValue(maxSize, slider.max));
  }, [minSize, preferredSize, maxSize]);

  const handleTitleChange = useCallback(
    ({ value }: InputChanged<string>) => {
      updateDefinition(id, 'title', value);
    },
    [id, updateDefinition]
  );

  const handleSliderChange = useCallback(
    ([nextMin, nextPreferred, nextMax]: [number, number, number]) => {
      setSliderMinSize(nextMin);
      setSliderPreferredSize(nextPreferred);
      setSliderMaxSize(nextMax);

      updateDefinition(id, 'minSize', roundNumber(Math.pow(nextMin, 1.1)));
      updateDefinition(
        id,
        'preferredSize',
        nextPreferred === preferredSliderDefault
          ? null
          : roundNumber(Math.pow(nextPreferred, 1.1))
      );
      updateDefinition(
        id,
        'maxSize',
        nextMax === slider.max ? null : roundNumber(Math.pow(nextMax, 1.1))
      );
    },
    [id, updateDefinition]
  );

  const handleAfterSliderChange = useCallback(() => {
    setSliderMinSize(getSliderValue(minSize, slider.min));
    setSliderPreferredSize(
      getSliderValue(preferredSize, preferredSliderDefault)
    );
    setSliderMaxSize(getSliderValue(maxSize, slider.max));
  }, [minSize, preferredSize, maxSize]);

  const handleMinSizeChange = useCallback(
    ({ value }: NumberInputChanged) => {
      updateDefinition(id, 'minSize', value == null ? null : getValue(value));
    },
    [id, updateDefinition]
  );

  const handlePreferredSizeChange = useCallback(
    ({ value }: NumberInputChanged) => {
      updateDefinition(
        id,
        'preferredSize',
        value == null || value === MAX - MIN_DISTANCE ? null : getValue(value)
      );
    },
    [id, updateDefinition]
  );

  const handleMaxSizeChange = useCallback(
    ({ value }: NumberInputChanged) => {
      updateDefinition(
        id,
        'maxSize',
        value == null || value === MAX ? null : getValue(value)
      );
    },
    [id, updateDefinition]
  );

  const minBytes = (minSize ?? 0) * 1024 * 1024;
  const preferredBytes = (preferredSize ?? 0) * 1024 * 1024;
  const maxBytes = maxSize == null ? 0 : maxSize * 1024 * 1024;

  const minSixty = `${formatBytes(minBytes * 60)}/${translate(
    'HourShorthand'
  )}`;
  const preferredSixty = preferredBytes
    ? `${formatBytes(preferredBytes * 60)}/${translate('HourShorthand')}`
    : translate('Unlimited');
  const maxSixty = maxBytes
    ? `${formatBytes(maxBytes * 60)}/${translate('HourShorthand')}`
    : translate('Unlimited');

  return (
    <div className={styles.qualityDefinition}>
      <div className={styles.quality}>{quality.name}</div>

      <div className={styles.title}>
        <TextInput
          name={`${id}.${title}`}
          value={title}
          onChange={handleTitleChange}
        />
      </div>

      <div className={styles.sizeLimit}>
        {/* eslint-disable-next-line @typescript-eslint/ban-ts-comment */}
        {/* @ts-ignore React version mismatch */}
        <ReactSlider
          className={styles.slider}
          min={slider.min}
          max={slider.max}
          step={slider.step}
          minDistance={MIN_DISTANCE * 3}
          value={[sliderMinSize, sliderPreferredSize, sliderMaxSize]}
          withTracks={true}
          // eslint-disable-next-line @typescript-eslint/ban-ts-comment
          // @ts-ignore allowCross is still available in the installed version
          allowCross={false}
          snapDragDisabled={true}
          pearling={true}
          renderThumb={thumbRenderer}
          renderTrack={trackRenderer}
          onChange={handleSliderChange}
          onAfterChange={handleAfterSliderChange}
        />

        <div className={styles.sizes}>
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

          <Popover
            anchor={<Label kind={kinds.WARNING}>{maxSixty}</Label>}
            title={translate('MaximumLimits')}
            body={
              <QualityDefinitionLimits
                bytes={maxBytes}
                message={translate('NoLimitForAnyRuntime')}
              />
            }
            position={tooltipPositions.BOTTOM}
          />
        </div>
      </div>

      {advancedSettings ? (
        <div className={styles.megabytesPerMinute}>
          <div>
            {translate('Min')}
            <NumberInput
              className={styles.sizeInput}
              name={`${id}.min`}
              value={minSize ?? MIN}
              min={MIN}
              max={(preferredSize ?? MAX) - MIN_DISTANCE}
              step={0.1}
              isFloat={true}
              onChange={handleMinSizeChange}
            />
          </div>

          <div>
            {translate('Preferred')}
            <NumberInput
              className={styles.sizeInput}
              name={`${id}.preferred`}
              value={preferredSize ?? MAX - MIN_DISTANCE}
              min={minSize ?? MIN}
              max={(maxSize ?? MAX) - MIN_DISTANCE}
              step={0.1}
              isFloat={true}
              onChange={handlePreferredSizeChange}
            />
          </div>

          <div>
            {translate('Max')}
            <NumberInput
              className={styles.sizeInput}
              name={`${id}.max`}
              value={maxSize ?? MAX}
              min={(preferredSize ?? minSize ?? MIN) + MIN_DISTANCE}
              max={MAX}
              step={0.1}
              isFloat={true}
              onChange={handleMaxSizeChange}
            />
          </div>
        </div>
      ) : null}
    </div>
  );
}

export default MovieQualityDefinition;
