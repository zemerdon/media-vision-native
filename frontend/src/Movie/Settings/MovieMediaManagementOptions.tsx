import React, { useCallback, useEffect } from 'react';
import Alert from 'Components/Alert';
import FieldSet from 'Components/FieldSet';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import { EnhancedSelectInputValue } from 'Components/Form/Select/EnhancedSelectInput';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import { inputTypes, kinds, sizes } from 'Helpers/Props';
import { useShowAdvancedSettings } from 'Settings/advancedSettingsStore';
import { useIsWindows } from 'System/Status/useSystemStatus';
import { InputChanged } from 'typings/inputs';
import { SettingsStateChange } from 'typings/Settings/SettingsState';
import translate from 'Utilities/String/translate';
import {
  MovieDownloadConfigModel,
  useManageMovieDownloadConfig,
} from './useMovieDownloadConfig';
import {
  MovieMediaManagementSettingsModel,
  useManageMovieMediaManagementSettings,
} from './useMovieMediaManagementSettings';
import {
  MovieQualityConfigModel,
  useManageMovieQualityConfig,
} from './useMovieQualityConfig';

const downloadPropersAndRepacksOptions: EnhancedSelectInputValue<number>[] = [
  {
    key: 0,
    get value() {
      return translate('PreferAndUpgrade');
    },
  },
  {
    key: 1,
    get value() {
      return translate('DoNotUpgradeAutomatically');
    },
  },
  {
    key: 2,
    get value() {
      return translate('DoNotPrefer');
    },
  },
];

const rescanAfterRefreshOptions: EnhancedSelectInputValue<string>[] = [
  {
    key: 'always',
    get value() {
      return translate('Always');
    },
  },
  {
    key: 'afterManual',
    get value() {
      return translate('AfterManualRefresh');
    },
  },
  {
    key: 'never',
    get value() {
      return translate('Never');
    },
  },
];

interface Props {
  setChildSave: (saveCallback: () => void) => void;
  onChildStateChange: (state: SettingsStateChange) => void;
}

function MovieMediaManagementOptions({
  setChildSave,
  onChildStateChange,
}: Props) {
  const showAdvancedSettings = useShowAdvancedSettings();
  const isWindows = useIsWindows();

  const {
    isFetching,
    isSaving,
    error,
    settings,
    hasSettings,
    hasPendingChanges,
    validationErrors,
    validationWarnings,
    saveSettings,
    updateSetting,
  } = useManageMovieMediaManagementSettings();

  const movieDownloadConfig = useManageMovieDownloadConfig();
  const movieQualityConfig = useManageMovieQualityConfig();

  const handleInputChange = useCallback(
    (change: InputChanged) => {
      const key = change.name as keyof MovieMediaManagementSettingsModel;
      updateSetting(
        key,
        change.value as MovieMediaManagementSettingsModel[typeof key]
      );
    },
    [updateSetting]
  );

  const handleDownloadInputChange = useCallback(
    (change: InputChanged<boolean>) => {
      const key = change.name as keyof MovieDownloadConfigModel;
      movieDownloadConfig.updateSetting(
        key,
        change.value as MovieDownloadConfigModel[typeof key]
      );
    },
    [movieDownloadConfig]
  );

  const handleQualityInputChange = useCallback(
    (change: InputChanged<number>) => {
      const key = change.name as keyof MovieQualityConfigModel;
      movieQualityConfig.updateSetting(
        key,
        change.value as MovieQualityConfigModel[typeof key]
      );
    },
    [movieQualityConfig]
  );

  const handleSaveAll = useCallback(() => {
    saveSettings();
    movieDownloadConfig.saveSettings();
    movieQualityConfig.saveSettings();
  }, [movieDownloadConfig, movieQualityConfig, saveSettings]);

  useEffect(() => {
    onChildStateChange({
      hasPendingChanges:
        hasPendingChanges ||
        movieDownloadConfig.hasPendingChanges ||
        movieQualityConfig.hasPendingChanges,
      isSaving:
        isSaving || movieDownloadConfig.isSaving || movieQualityConfig.isSaving,
    });
  }, [
    hasPendingChanges,
    isSaving,
    movieDownloadConfig.hasPendingChanges,
    movieDownloadConfig.isSaving,
    movieQualityConfig.hasPendingChanges,
    movieQualityConfig.isSaving,
    onChildStateChange,
  ]);

  useEffect(() => {
    setChildSave(handleSaveAll);
  }, [handleSaveAll, setChildSave]);

  return (
    <>
      {isFetching ? (
        <FieldSet legend={translate('FileManagement')}>
          <LoadingIndicator />
        </FieldSet>
      ) : null}

      {!isFetching && error ? (
        <FieldSet legend={translate('FileManagement')}>
          <Alert kind={kinds.DANGER}>
            {translate('MovieMediaManagementSettingsLoadError')}
          </Alert>
        </FieldSet>
      ) : null}

      {hasSettings && !isFetching && !error ? (
        <Form
          id="movieMediaManagementSettings"
          validationErrors={validationErrors}
          validationWarnings={validationWarnings}
        >
          <FieldSet legend={translate('Folders')}>
            <FormGroup size={sizes.MEDIUM}>
              <FormLabel>{translate('CreateEmptyMovieFolders')}</FormLabel>

              <FormInputGroup
                type={inputTypes.CHECK}
                name="createEmptyMovieFolders"
                helpText={translate('CreateEmptyMovieFoldersHelpText')}
                onChange={handleInputChange}
                {...settings.createEmptyMovieFolders}
              />
            </FormGroup>

            <FormGroup size={sizes.MEDIUM}>
              <FormLabel>{translate('DeleteEmptyFolders')}</FormLabel>

              <FormInputGroup
                type={inputTypes.CHECK}
                name="deleteEmptyFolders"
                helpText={translate('DeleteEmptyMovieFoldersHelpText')}
                onChange={handleInputChange}
                {...settings.deleteEmptyFolders}
              />
            </FormGroup>
          </FieldSet>

          <FieldSet legend={translate('Importing')}>
            <FormGroup size={sizes.MEDIUM}>
              <FormLabel>
                {translate('SkipFreeSpaceCheckWhenImporting')}
              </FormLabel>

              <FormInputGroup
                type={inputTypes.CHECK}
                name="skipFreeSpaceCheckWhenImporting"
                helpText={translate('SkipFreeSpaceCheckWhenImportingHelpText')}
                onChange={handleInputChange}
                {...settings.skipFreeSpaceCheckWhenImporting}
              />
            </FormGroup>

            <FormGroup size={sizes.MEDIUM}>
              <FormLabel>{translate('MinimumFreeSpace')}</FormLabel>

              <FormInputGroup
                type={inputTypes.NUMBER}
                unit="MB"
                min={100}
                name="minimumFreeSpaceWhenImporting"
                helpText={translate('MinimumFreeSpaceHelpText')}
                onChange={handleInputChange}
                {...settings.minimumFreeSpaceWhenImporting}
              />
            </FormGroup>

            {movieDownloadConfig.hasSettings &&
            !movieDownloadConfig.isFetching &&
            !movieDownloadConfig.error ? (
              <FormGroup size={sizes.MEDIUM}>
                <FormLabel>{translate('UseHardlinksInsteadOfCopy')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.CHECK}
                  name="copyUsingHardlinks"
                  helpText={translate('CopyUsingHardlinksMovieHelpText')}
                  onChange={handleDownloadInputChange}
                  {...movieDownloadConfig.settings.copyUsingHardlinks}
                />
              </FormGroup>
            ) : null}

            {movieDownloadConfig.error ? (
              <Alert kind={kinds.DANGER}>
                {translate('DownloadClientOptionsLoadError')}
              </Alert>
            ) : null}

            <FormGroup
              advancedSettings={showAdvancedSettings}
              isAdvanced={true}
              size={sizes.MEDIUM}
            >
              <FormLabel>{translate('ImportUsingScript')}</FormLabel>

              <FormInputGroup
                type={inputTypes.CHECK}
                name="useScriptImport"
                helpText={translate('ImportUsingScriptHelpText')}
                onChange={handleInputChange}
                {...settings.useScriptImport}
              />
            </FormGroup>

            {settings.useScriptImport.value ? (
              <FormGroup
                size={sizes.MEDIUM}
                advancedSettings={showAdvancedSettings}
                isAdvanced={true}
              >
                <FormLabel>{translate('ImportScriptPath')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.PATH}
                  includeFiles={true}
                  name="scriptImportPath"
                  helpText={translate('ImportScriptPathHelpText')}
                  onChange={handleInputChange}
                  {...settings.scriptImportPath}
                />
              </FormGroup>
            ) : null}

            <FormGroup size={sizes.MEDIUM}>
              <FormLabel>{translate('ImportExtraFiles')}</FormLabel>

              <FormInputGroup
                type={inputTypes.CHECK}
                name="importExtraFiles"
                helpText={translate('ImportExtraFilesMovieHelpText')}
                onChange={handleInputChange}
                {...settings.importExtraFiles}
              />
            </FormGroup>

            {settings.importExtraFiles.value ? (
              <FormGroup
                size={sizes.MEDIUM}
                advancedSettings={showAdvancedSettings}
                isAdvanced={true}
              >
                <FormLabel>{translate('ImportExtraFiles')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.TEXT}
                  name="extraFileExtensions"
                  helpTexts={[
                    translate('ExtraFileExtensionsHelpText'),
                    translate('ExtraFileExtensionsHelpTextsExamples'),
                  ]}
                  onChange={handleInputChange}
                  {...settings.extraFileExtensions}
                />
              </FormGroup>
            ) : null}
          </FieldSet>

          <FieldSet legend={translate('FileManagement')}>
            <FormGroup size={sizes.MEDIUM}>
              <FormLabel>{translate('UnmonitorDeletedMovies')}</FormLabel>

              <FormInputGroup
                type={inputTypes.CHECK}
                name="autoUnmonitorPreviouslyDownloadedMovies"
                helpText={translate('UnmonitorDeletedMoviesHelpText')}
                onChange={handleInputChange}
                {...settings.autoUnmonitorPreviouslyDownloadedMovies}
              />
            </FormGroup>

            {movieQualityConfig.hasSettings &&
            !movieQualityConfig.isFetching &&
            !movieQualityConfig.error ? (
              <FormGroup
                advancedSettings={showAdvancedSettings}
                isAdvanced={true}
                size={sizes.MEDIUM}
              >
                <FormLabel>{translate('DownloadPropersAndRepacks')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="downloadPropersAndRepacks"
                  helpTexts={[
                    translate('MovieDownloadPropersAndRepacksHelpText'),
                    translate('DownloadPropersAndRepacksHelpTextCustomFormat'),
                  ]}
                  helpTextWarning={
                    movieQualityConfig.settings.downloadPropersAndRepacks
                      .value === 2
                      ? translate('DownloadPropersAndRepacksHelpTextWarning')
                      : undefined
                  }
                  values={downloadPropersAndRepacksOptions}
                  onChange={handleQualityInputChange}
                  {...movieQualityConfig.settings.downloadPropersAndRepacks}
                />
              </FormGroup>
            ) : null}

            {movieQualityConfig.error ? (
              <Alert kind={kinds.DANGER}>
                {translate('MovieQualitySettingsLoadError')}
              </Alert>
            ) : null}

            <FormGroup
              advancedSettings={showAdvancedSettings}
              isAdvanced={true}
              size={sizes.MEDIUM}
            >
              <FormLabel>{translate('AnalyseVideoFiles')}</FormLabel>

              <FormInputGroup
                type={inputTypes.CHECK}
                name="enableMediaInfo"
                helpText={translate('AnalyseVideoFilesHelpText')}
                onChange={handleInputChange}
                {...settings.enableMediaInfo}
              />
            </FormGroup>

            <FormGroup
              size={sizes.MEDIUM}
              advancedSettings={showAdvancedSettings}
              isAdvanced={true}
            >
              <FormLabel>
                {translate('RescanMovieFolderAfterRefresh')}
              </FormLabel>

              <FormInputGroup
                type={inputTypes.SELECT}
                name="rescanAfterRefresh"
                helpText={translate('RescanAfterRefreshMovieHelpText')}
                helpTextWarning={translate('RescanAfterRefreshHelpTextWarning')}
                values={rescanAfterRefreshOptions}
                onChange={handleInputChange}
                {...settings.rescanAfterRefresh}
              />
            </FormGroup>

            <FormGroup
              size={sizes.MEDIUM}
              advancedSettings={showAdvancedSettings}
              isAdvanced={true}
            >
              <FormLabel>{translate('RecyclingBin')}</FormLabel>

              <FormInputGroup
                type={inputTypes.PATH}
                name="recycleBin"
                includeFiles={false}
                helpText={translate('MovieRecyclingBinHelpText')}
                onChange={handleInputChange}
                {...settings.recycleBin}
              />
            </FormGroup>

            <FormGroup
              size={sizes.MEDIUM}
              advancedSettings={showAdvancedSettings}
              isAdvanced={true}
            >
              <FormLabel>{translate('RecyclingBinCleanup')}</FormLabel>

              <FormInputGroup
                type={inputTypes.NUMBER}
                name="recycleBinCleanupDays"
                min={0}
                helpText={translate('RecyclingBinCleanupHelpText')}
                helpTextWarning={translate(
                  'RecyclingBinCleanupHelpTextWarning'
                )}
                onChange={handleInputChange}
                {...settings.recycleBinCleanupDays}
              />
            </FormGroup>
          </FieldSet>

          {showAdvancedSettings && !isWindows ? (
            <FieldSet legend={translate('Permissions')}>
              <FormGroup
                advancedSettings={showAdvancedSettings}
                isAdvanced={true}
                size={sizes.MEDIUM}
              >
                <FormLabel>{translate('SetPermissions')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.CHECK}
                  name="setPermissionsLinux"
                  helpText={translate('SetPermissionsLinuxHelpText')}
                  helpTextWarning={translate(
                    'SetPermissionsLinuxHelpTextWarning'
                  )}
                  onChange={handleInputChange}
                  {...settings.setPermissionsLinux}
                />
              </FormGroup>

              <FormGroup
                size={sizes.MEDIUM}
                advancedSettings={showAdvancedSettings}
                isAdvanced={true}
              >
                <FormLabel>{translate('ChmodFolder')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.UMASK}
                  name="chmodFolder"
                  helpText={translate('ChmodFolderHelpText')}
                  helpTextWarning={translate('ChmodFolderHelpTextWarning')}
                  onChange={handleInputChange}
                  {...settings.chmodFolder}
                />
              </FormGroup>

              <FormGroup
                size={sizes.MEDIUM}
                advancedSettings={showAdvancedSettings}
                isAdvanced={true}
              >
                <FormLabel>{translate('ChownGroup')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.TEXT}
                  name="chownGroup"
                  helpText={translate('ChownGroupHelpText')}
                  helpTextWarning={translate('ChownGroupHelpTextWarning')}
                  onChange={handleInputChange}
                  {...settings.chownGroup}
                />
              </FormGroup>
            </FieldSet>
          ) : null}
        </Form>
      ) : null}
    </>
  );
}

export default MovieMediaManagementOptions;
