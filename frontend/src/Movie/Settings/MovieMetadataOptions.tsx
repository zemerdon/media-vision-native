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
import { InputChanged } from 'typings/inputs';
import {
  OnChildStateChange,
  SetChildSave,
} from 'typings/Settings/SettingsState';
import translate from 'Utilities/String/translate';
import {
  MovieMetadataConfigModel,
  useManageMovieMetadataConfig,
} from './useMovieMetadataConfig';

const certificationCountryOptions: EnhancedSelectInputValue<string>[] = [
  { key: 'AU', value: 'Australia' },
  { key: 'BR', value: 'Brazil' },
  { key: 'CA', value: 'Canada' },
  { key: 'FR', value: 'France' },
  { key: 'DE', value: 'Germany' },
  { key: 'GB', value: 'Great Britain' },
  { key: 'IN', value: 'India' },
  { key: 'IE', value: 'Ireland' },
  { key: 'IT', value: 'Italy' },
  { key: 'NZ', value: 'New Zealand' },
  { key: 'RO', value: 'Romania' },
  { key: 'ES', value: 'Spain' },
  { key: 'US', value: 'United States' },
];

interface Props {
  setChildSave: SetChildSave;
  onChildStateChange: OnChildStateChange;
}

function MovieMetadataOptions({ setChildSave, onChildStateChange }: Props) {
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
  } = useManageMovieMetadataConfig();

  const handleInputChange = useCallback(
    ({ name, value }: InputChanged) => {
      const key = name as keyof MovieMetadataConfigModel;
      updateSetting(key, value as MovieMetadataConfigModel[typeof key]);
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
    <FieldSet legend={translate('Movies')}>
      {isFetching ? <LoadingIndicator /> : null}

      {!isFetching && error ? (
        <Alert kind={kinds.DANGER}>Unable to load Movie metadata options</Alert>
      ) : null}

      {hasSettings && isFetched && !error ? (
        <Form>
          <FormGroup>
            <FormLabel>{translate('CertificationCountry')}</FormLabel>

            <FormInputGroup
              type={inputTypes.SELECT}
              name="certificationCountry"
              values={certificationCountryOptions}
              helpText={translate('CertificationCountryHelpText')}
              onChange={handleInputChange}
              {...settings.certificationCountry}
            />
          </FormGroup>
        </Form>
      ) : null}
    </FieldSet>
  );
}

export default MovieMetadataOptions;
