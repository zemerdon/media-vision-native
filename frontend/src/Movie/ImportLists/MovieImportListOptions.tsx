import React, { useCallback, useEffect } from 'react';
import Alert from 'Components/Alert';
import FieldSet from 'Components/FieldSet';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import { EnhancedSelectInputValue } from 'Components/Form/Select/EnhancedSelectInput';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import { inputTypes, kinds } from 'Helpers/Props';
import { useShowAdvancedSettings } from 'Settings/advancedSettingsStore';
import { InputChanged } from 'typings/inputs';
import {
  OnChildStateChange,
  SetChildSave,
} from 'typings/Settings/SettingsState';
import translate from 'Utilities/String/translate';
import {
  MovieImportListConfigModel,
  useManageMovieImportListConfig,
} from './useMovieImportListConfig';

const cleanLibraryLevelOptions: EnhancedSelectInputValue<number>[] = [
  {
    key: 0,
    get value() {
      return translate('Disabled');
    },
  },
  {
    key: 1,
    get value() {
      return translate('LogOnly');
    },
  },
  {
    key: 2,
    get value() {
      return translate('KeepAndUnmonitorMovie');
    },
  },
  {
    key: 3,
    get value() {
      return translate('RemoveMovieAndKeepFiles');
    },
  },
  {
    key: 4,
    get value() {
      return translate('RemoveMovieAndDeleteFiles');
    },
  },
];

interface Props {
  setChildSave: SetChildSave;
  onChildStateChange: OnChildStateChange;
}

function MovieImportListOptions({ setChildSave, onChildStateChange }: Props) {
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
  } = useManageMovieImportListConfig();

  const handleInputChange = useCallback(
    (change: InputChanged<number>) => {
      const key = change.name as keyof MovieImportListConfigModel;
      updateSetting(
        key,
        change.value as MovieImportListConfigModel[typeof key]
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

  if (!showAdvancedSettings) {
    return null;
  }

  return (
    <FieldSet legend={translate('Options')}>
      {isFetching ? <LoadingIndicator /> : null}

      {!isFetching && error ? (
        <Alert kind={kinds.DANGER}>
          {translate('MovieImportListOptionsLoadError')}
        </Alert>
      ) : null}

      {hasSettings && isFetched && !error ? (
        <Form>
          <FormGroup advancedSettings={showAdvancedSettings} isAdvanced={true}>
            <FormLabel>{translate('CleanLibraryLevel')}</FormLabel>

            <FormInputGroup
              type={inputTypes.SELECT}
              name="cleanLibraryLevel"
              values={cleanLibraryLevelOptions}
              helpText={translate('MovieImportListCleanLibraryLevelHelpText')}
              onChange={handleInputChange}
              {...settings.cleanLibraryLevel}
            />
          </FormGroup>
        </Form>
      ) : null}
    </FieldSet>
  );
}

export default MovieImportListOptions;
