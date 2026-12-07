import React, { useCallback, useEffect, useState } from 'react';
import Alert from 'Components/Alert';
import FieldSet from 'Components/FieldSet';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputButton from 'Components/Form/FormInputButton';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import { EnhancedSelectInputValue } from 'Components/Form/Select/EnhancedSelectInput';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import useDebounce from 'Helpers/Hooks/useDebounce';
import useModalOpenState from 'Helpers/Hooks/useModalOpenState';
import { inputTypes, kinds, sizes } from 'Helpers/Props';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import MovieNamingModal from './MovieNamingModal';
import {
  MovieNamingSettingsModel,
  useManageMovieNamingSettings,
  useMovieNamingExamples,
} from './useMovieNamingSettings';
import styles from '../Naming/Naming.css';

interface MovieNamingProps {
  setChildSave: (saveCallback: () => void) => void;
  onChildStateChange: (state: {
    isSaving: boolean;
    hasPendingChanges: boolean;
  }) => void;
}

interface MovieNamingModalOptions {
  name: keyof Pick<
    MovieNamingSettingsModel,
    'standardMovieFormat' | 'movieFolderFormat'
  >;
  file: boolean;
}

const colonReplacementOptions: EnhancedSelectInputValue<number>[] = [
  { key: 0, value: translate('Delete') },
  { key: 1, value: translate('ReplaceWithDash') },
  { key: 2, value: translate('ReplaceWithSpaceDash') },
  { key: 3, value: translate('ReplaceWithSpaceDashSpace') },
  {
    key: 4,
    value: translate('SmartReplace'),
    hint: translate('SmartReplaceHint'),
  },
  {
    key: 5,
    value: translate('Custom'),
    hint: translate('CustomColonReplacementFormatHint'),
  },
];

function MovieNaming({ setChildSave, onChildStateChange }: MovieNamingProps) {
  const {
    settings,
    updateSetting,
    isFetching,
    error,
    hasSettings,
    hasPendingChanges,
    isSaving,
    saveSettings,
    validationErrors,
    validationWarnings,
  } = useManageMovieNamingSettings();

  const debouncedSettings = useDebounce(settings, 300);
  const { examples } = useMovieNamingExamples(debouncedSettings);
  const [isNamingModalOpen, setNamingModalOpen, setNamingModalClosed] =
    useModalOpenState(false);
  const [namingModalOptions, setNamingModalOptions] =
    useState<MovieNamingModalOptions | null>(null);

  const handleInputChange = useCallback(
    (change: InputChanged) => {
      const key = change.name as keyof MovieNamingSettingsModel;
      updateSetting(key, change.value as MovieNamingSettingsModel[typeof key]);
    },
    [updateSetting]
  );

  const handleStandardNamingModalOpen = useCallback(() => {
    setNamingModalOptions({
      name: 'standardMovieFormat',
      file: true,
    });
    setNamingModalOpen();
  }, [setNamingModalOpen]);

  const handleMovieFolderNamingModalOpen = useCallback(() => {
    setNamingModalOptions({
      name: 'movieFolderFormat',
      file: false,
    });
    setNamingModalOpen();
  }, [setNamingModalOpen]);

  useEffect(() => {
    onChildStateChange({
      hasPendingChanges,
      isSaving,
    });
  }, [hasPendingChanges, isSaving, onChildStateChange]);

  useEffect(() => {
    setChildSave(saveSettings);
  }, [saveSettings, setChildSave]);

  const renameMovies = hasSettings && settings.renameMovies.value;
  const replaceIllegalCharacters =
    hasSettings && settings.replaceIllegalCharacters.value;
  const standardMovieFormatHelpTexts = [
    translate('StandardMovieFormatHelpText'),
  ];
  const movieFolderFormatHelpTexts = [translate('MovieFolderFormatHelpText')];
  const standardMovieFormatErrors = [];
  const movieFolderFormatErrors = [];

  if (examples?.movieExample) {
    standardMovieFormatHelpTexts.push(
      `${translate('Movie')}: ${examples.movieExample}`
    );
  } else if (examples) {
    standardMovieFormatErrors.push({ message: translate('InvalidFormat') });
  }

  if (examples?.movieFolderExample) {
    movieFolderFormatHelpTexts.push(
      `${translate('Example')}: ${examples.movieFolderExample}`
    );
  } else if (examples) {
    movieFolderFormatErrors.push({ message: translate('InvalidFormat') });
  }

  return (
    <FieldSet legend={translate('MovieNaming')}>
      {isFetching ? <LoadingIndicator /> : null}

      {!isFetching && error ? (
        <Alert kind={kinds.DANGER}>
          {translate('MovieNamingSettingsLoadError')}
        </Alert>
      ) : null}

      {hasSettings && !isFetching && !error ? (
        <Form
          validationErrors={validationErrors}
          validationWarnings={validationWarnings}
        >
          <FormGroup size={sizes.MEDIUM}>
            <FormLabel>{translate('RenameMovies')}</FormLabel>

            <FormInputGroup
              type={inputTypes.CHECK}
              name="renameMovies"
              helpText={translate('RenameMoviesHelpText')}
              onChange={handleInputChange}
              {...settings.renameMovies}
            />
          </FormGroup>

          <FormGroup size={sizes.MEDIUM}>
            <FormLabel>{translate('ReplaceIllegalCharacters')}</FormLabel>

            <FormInputGroup
              type={inputTypes.CHECK}
              name="replaceIllegalCharacters"
              helpText={translate('ReplaceIllegalCharactersHelpText')}
              onChange={handleInputChange}
              {...settings.replaceIllegalCharacters}
            />
          </FormGroup>

          {replaceIllegalCharacters ? (
            <FormGroup size={sizes.MEDIUM}>
              <FormLabel>{translate('ColonReplacement')}</FormLabel>

              <FormInputGroup
                type={inputTypes.SELECT}
                name="colonReplacementFormat"
                values={colonReplacementOptions}
                helpText={translate('ColonReplacementFormatHelpText')}
                onChange={handleInputChange}
                {...settings.colonReplacementFormat}
              />
            </FormGroup>
          ) : null}

          {replaceIllegalCharacters &&
          settings.colonReplacementFormat.value === 5 ? (
            <FormGroup size={sizes.MEDIUM}>
              <FormLabel>{translate('CustomColonReplacement')}</FormLabel>

              <FormInputGroup
                type={inputTypes.TEXT}
                name="customColonReplacementFormat"
                helpText={translate('CustomColonReplacementFormatHelpText')}
                onChange={handleInputChange}
                {...settings.customColonReplacementFormat}
              />
            </FormGroup>
          ) : null}

          {renameMovies ? (
            <FormGroup size={sizes.MEDIUM}>
              <FormLabel>{translate('StandardMovieFormat')}</FormLabel>

              <FormInputGroup
                inputClassName={styles.namingInput}
                type={inputTypes.TEXT}
                name="standardMovieFormat"
                buttons={
                  <FormInputButton
                    isHelpButton={true}
                    aria-label={translate('FileNameTokens')}
                    onPress={handleStandardNamingModalOpen}
                  >
                    ?
                  </FormInputButton>
                }
                {...settings.standardMovieFormat}
                helpTexts={standardMovieFormatHelpTexts}
                errors={[
                  ...standardMovieFormatErrors,
                  ...settings.standardMovieFormat.errors,
                ]}
                onChange={handleInputChange}
              />
            </FormGroup>
          ) : null}

          <FormGroup size={sizes.MEDIUM}>
            <FormLabel>{translate('MovieFolderFormat')}</FormLabel>

            <FormInputGroup
              inputClassName={styles.namingInput}
              type={inputTypes.TEXT}
              name="movieFolderFormat"
              buttons={
                <FormInputButton
                  isHelpButton={true}
                  aria-label={translate('FolderNameTokens')}
                  onPress={handleMovieFolderNamingModalOpen}
                >
                  ?
                </FormInputButton>
              }
              {...settings.movieFolderFormat}
              helpTexts={movieFolderFormatHelpTexts}
              errors={[
                ...movieFolderFormatErrors,
                ...settings.movieFolderFormat.errors,
              ]}
              onChange={handleInputChange}
            />
          </FormGroup>

          {namingModalOptions ? (
            <MovieNamingModal
              isOpen={isNamingModalOpen}
              {...namingModalOptions}
              value={settings[namingModalOptions.name].value}
              onInputChange={handleInputChange}
              onModalClose={setNamingModalClosed}
            />
          ) : null}
        </Form>
      ) : null}
    </FieldSet>
  );
}

export default MovieNaming;
