import React, { useCallback, useEffect } from 'react';
import Alert from 'Components/Alert';
import FieldSet from 'Components/FieldSet';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import { inputTypes, kinds } from 'Helpers/Props';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import { useShowAdvancedSettings } from 'Settings/advancedSettingsStore';
import RssGapRecoveryHistory from 'Settings/Indexers/Options/RssGapRecoveryHistory';
import formAlignment from 'System/Shared/OpticalFormAlignment.css';
import { InputChanged } from 'typings/inputs';
import {
  OnChildStateChange,
  SetChildSave,
} from 'typings/Settings/SettingsState';
import translate from 'Utilities/String/translate';
import {
  MovieIndexerConfigModel,
  useManageMovieIndexerConfig,
} from './useMovieIndexerConfig';

interface Props {
  setChildSave: SetChildSave;
  onChildStateChange: OnChildStateChange;
}

function MovieIndexerOptions({ setChildSave, onChildStateChange }: Props) {
  const showAdvancedSettings = useShowAdvancedSettings();
  const {
    isFetching,
    isFetched,
    isSaving,
    error,
    settings,
    hasSettings,
    hasPendingChanges,
    saveSettings,
    updateSetting,
  } = useManageMovieIndexerConfig();

  const handleInputChange = useCallback(
    ({ name, value }: InputChanged) => {
      const key = name as keyof MovieIndexerConfigModel;
      updateSetting(key, value as MovieIndexerConfigModel[typeof key]);
    },
    [updateSetting]
  );

  const handleWhitelistedSubtitleChange = useCallback(
    ({ value }: InputChanged<string[] | null>) => {
      updateSetting(
        'whitelistedHardcodedSubs',
        value?.filter(Boolean).join(',') ?? ''
      );
    },
    [updateSetting]
  );

  useEffect(() => {
    setChildSave(saveSettings);
  }, [saveSettings, setChildSave]);

  useEffect(() => {
    onChildStateChange({
      isSaving,
      hasPendingChanges,
    });
  }, [hasPendingChanges, isSaving, onChildStateChange]);

  return (
    <FieldSet legend={translate('Options')}>
      {isFetching ? <LoadingIndicator /> : null}

      {!isFetching && error ? (
        <Alert kind={kinds.DANGER}>
          {translate('IndexerOptionsLoadError')}
        </Alert>
      ) : null}

      {hasSettings && isFetched && !error ? (
        <Form className={formAlignment.indexers}>
          <FormGroup>
            <FormLabel>{translate('MinimumAge')}</FormLabel>

            <FormInputGroup
              type={inputTypes.NUMBER}
              name="minimumAge"
              min={0}
              unit="minutes"
              helpText={translate('MinimumAgeHelpText')}
              onChange={handleInputChange}
              {...settings.minimumAge}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('Retention')}</FormLabel>

            <FormInputGroup
              type={inputTypes.NUMBER}
              name="retention"
              min={0}
              unit="days"
              helpText={translate('RetentionHelpText')}
              onChange={handleInputChange}
              {...settings.retention}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('MaximumSize')}</FormLabel>

            <FormInputGroup
              type={inputTypes.NUMBER}
              name="maximumSize"
              min={0}
              unit="MB"
              helpText={translate('MaximumSizeHelpText')}
              onChange={handleInputChange}
              {...settings.maximumSize}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('PreferIndexerFlags')}</FormLabel>

            <FormInputGroup
              type={inputTypes.CHECK}
              name="preferIndexerFlags"
              helpText={translate('PreferIndexerFlagsHelpText')}
              onChange={handleInputChange}
              {...settings.preferIndexerFlags}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('AvailabilityDelay')}</FormLabel>

            <FormInputGroup
              type={inputTypes.NUMBER}
              name="availabilityDelay"
              unit="days"
              helpText={translate('AvailabilityDelayHelpText')}
              onChange={handleInputChange}
              {...settings.availabilityDelay}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>Automatic RSS Gap Recovery</FormLabel>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="autoRssGapRecovery"
              helpText="Search monitored missing releases when an indexer RSS feed misses a time period. Off by default; searches are rate-limited separately for this manager."
              onChange={handleInputChange}
              {...settings.autoRssGapRecovery}
            />
          </FormGroup>

          <FormGroup advancedSettings={showAdvancedSettings} isAdvanced={true}>
            <FormLabel>Maximum Searches per Gap</FormLabel>
            <FormInputGroup
              type={inputTypes.NUMBER}
              name="rssGapRecoveryMaxSearches"
              min={1}
              max={25}
              helpText="Limit targeted automatic searches for each recovery attempt (1–25)."
              onChange={handleInputChange}
              {...settings.rssGapRecoveryMaxSearches}
            />
          </FormGroup>

          <FormGroup advancedSettings={showAdvancedSettings} isAdvanced={true}>
            <FormLabel>Recovery Cooldown</FormLabel>
            <FormInputGroup
              type={inputTypes.NUMBER}
              name="rssGapRecoveryCooldownMinutes"
              min={15}
              max={1440}
              unit="minutes"
              helpText="Wait before another recovery attempt for this manager, including gaps from other indexers."
              onChange={handleInputChange}
              {...settings.rssGapRecoveryCooldownMinutes}
            />
          </FormGroup>

          <FormGroup advancedSettings={showAdvancedSettings} isAdvanced={true}>
            <FormLabel>Automatically Download Matches</FormLabel>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="rssGapRecoveryAutoGrab"
              helpText="Off by default. When enabled, eligible releases may enter this manager's normal download queue, subject to all existing quality and monitoring rules."
              onChange={handleInputChange}
              {...settings.rssGapRecoveryAutoGrab}
            />
          </FormGroup>

          <FormGroup advancedSettings={showAdvancedSettings} isAdvanced={true}>
            <FormLabel>{translate('RssSyncInterval')}</FormLabel>

            <FormInputGroup
              type={inputTypes.NUMBER}
              name="rssSyncInterval"
              min={0}
              max={120}
              unit="minutes"
              helpText={translate('MovieRssSyncIntervalHelpText')}
              helpTextWarning={translate('MovieRssSyncIntervalHelpTextWarning')}
              onChange={handleInputChange}
              {...settings.rssSyncInterval}
            />
          </FormGroup>

          <FormGroup advancedSettings={showAdvancedSettings} isAdvanced={true}>
            <FormLabel>{translate('WhitelistedSubtitleTags')}</FormLabel>

            <FormInputGroup
              type={inputTypes.TEXT_TAG}
              name="whitelistedHardcodedSubs"
              value={
                settings.whitelistedHardcodedSubs.value
                  ? settings.whitelistedHardcodedSubs.value
                      .split(',')
                      .map((value) => value.trim())
                      .filter(Boolean)
                  : []
              }
              helpText={translate('WhitelistedHardcodedSubsHelpText')}
              errors={settings.whitelistedHardcodedSubs.errors}
              warnings={settings.whitelistedHardcodedSubs.warnings}
              onChange={handleWhitelistedSubtitleChange}
            />
          </FormGroup>

          <FormGroup advancedSettings={showAdvancedSettings} isAdvanced={true}>
            <FormLabel>{translate('AllowHardcodedSubs')}</FormLabel>

            <FormInputGroup
              type={inputTypes.CHECK}
              name="allowHardcodedSubs"
              helpText={translate('AllowHardcodedSubsHelpText')}
              onChange={handleInputChange}
              {...settings.allowHardcodedSubs}
            />
          </FormGroup>
        </Form>
      ) : null}
      {hasSettings && isFetched && !error ? (
        <RssGapRecoveryHistory
          apiRoot={MOVIE_API_ROOT}
          path="/config/movie-indexer/rss-gap-recovery"
        />
      ) : null}
    </FieldSet>
  );
}

export default MovieIndexerOptions;
