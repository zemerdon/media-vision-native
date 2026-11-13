import React, { useCallback, useEffect, useMemo } from 'react';
import Alert from 'Components/Alert';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import ProviderFieldFormGroup from 'Components/Form/ProviderFieldFormGroup';
import Button from 'Components/Link/Button';
import SpinnerErrorButton from 'Components/Link/SpinnerErrorButton';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { inputTypes, kinds } from 'Helpers/Props';
import { getMovieAvailabilityOptions } from 'Movie/Availability/MovieAvailability';
import { useMovieQualityProfiles } from 'Movie/Quality/useMovieQualityProfiles';
import { useMovieRootFolders } from 'Movie/RootFolder/useMovieRootFolders';
import { useShowAdvancedSettings } from 'Settings/advancedSettingsStore';
import styles from 'Settings/ImportLists/ImportLists/EditImportListModalContent.css';
import { SelectedSchema } from 'Settings/useProviderSchema';
import { EnhancedSelectInputChanged, InputChanged } from 'typings/inputs';
import formatShortTimeSpan from 'Utilities/Date/formatShortTimeSpan';
import translate from 'Utilities/String/translate';
import { useManageMovieImportList } from './useMovieImportLists';

interface EditMovieImportListModalProps {
  id?: number;
  cloneId?: number;
  selectedSchema?: SelectedSchema;
  isOpen: boolean;
  onModalClose: () => void;
  onDeletePress?: () => void;
}

function EditMovieImportListModal({
  id,
  cloneId,
  selectedSchema,
  isOpen,
  onModalClose,
  onDeletePress,
}: EditMovieImportListModalProps) {
  const showAdvancedSettings = useShowAdvancedSettings();
  const { data: rootFolders } = useMovieRootFolders();
  const { data: qualityProfiles } = useMovieQualityProfiles();

  const defaultRootFolderId = rootFolders[0]?.id ?? 0;
  const defaultQualityProfileId = qualityProfiles[0]?.id ?? 0;

  const {
    item,
    updateFieldValue,
    updateValue,
    saveProvider,
    isSaving,
    saveError,
    testProvider,
    isTesting,
    validationErrors,
    validationWarnings,
  } = useManageMovieImportList(
    id,
    selectedSchema,
    defaultRootFolderId,
    defaultQualityProfileId,
    cloneId
  );

  const wasSaving = usePrevious(isSaving);

  const {
    implementationName = '',
    name,
    enabled,
    enableAutomaticAdd,
    searchOnAdd,
    monitored,
    minimumAvailability,
    rootFolderId,
    qualityProfileId,
    tags,
    minRefreshInterval,
    fields,
  } = item;

  const rootFolderValues = useMemo(
    () => [
      {
        key: 0,
        value: translate('SelectMovieRootFolder'),
        isDisabled: true,
      },
      ...rootFolders.map((rootFolder) => ({
        key: rootFolder.id,
        value: rootFolder.path,
      })),
    ],
    [rootFolders]
  );

  const availabilityValues = useMemo(() => getMovieAvailabilityOptions(), []);

  const qualityProfileValues = useMemo(
    () => [
      {
        key: 0,
        value: translate('QualityProfile'),
        isDisabled: true,
      },
      ...qualityProfiles.map((profile) => ({
        key: profile.id,
        value: profile.name,
      })),
    ],
    [qualityProfiles]
  );

  const handleInputChange = useCallback(
    (change: InputChanged) => {
      // @ts-expect-error InputChanged does not preserve provider keys.
      updateValue(change.name, change.value);
    },
    [updateValue]
  );

  const handleFieldChange = useCallback(
    ({
      name,
      value,
      additionalProperties,
    }: EnhancedSelectInputChanged<unknown>) => {
      updateFieldValue({ [name]: value, ...additionalProperties });
    },
    [updateFieldValue]
  );

  useEffect(() => {
    if (wasSaving && !isSaving && !saveError) {
      onModalClose();
    }
  }, [isSaving, wasSaving, saveError, onModalClose]);

  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>
          {id && !cloneId
            ? translate('EditImportListImplementation', {
                implementationName,
              })
            : translate('AddImportListImplementation', {
                implementationName,
              })}
        </ModalHeader>

        <ModalBody>
          <Form
            validationErrors={validationErrors}
            validationWarnings={validationWarnings}
          >
            {minRefreshInterval?.value ? (
              <Alert kind={kinds.INFO} className={styles.message}>
                {translate('ListWillRefreshEveryInterval', {
                  refreshInterval: formatShortTimeSpan(
                    minRefreshInterval.value
                  ),
                })}
              </Alert>
            ) : null}

            <FormGroup>
              <FormLabel>{translate('Name')}</FormLabel>
              <FormInputGroup
                type={inputTypes.TEXT}
                name="name"
                {...name}
                onChange={handleInputChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('Enabled')}</FormLabel>
              <FormInputGroup
                type={inputTypes.CHECK}
                name="enabled"
                helpText={translate('MovieImportListEnabledHelpText')}
                {...enabled}
                onChange={handleInputChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('EnableAutomaticAdd')}</FormLabel>
              <FormInputGroup
                type={inputTypes.CHECK}
                name="enableAutomaticAdd"
                helpText={translate('EnableAutomaticAddMoviesHelpText')}
                {...enableAutomaticAdd}
                onChange={handleInputChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('MovieImportListSearchOnAdd')}</FormLabel>
              <FormInputGroup
                type={inputTypes.CHECK}
                name="searchOnAdd"
                helpText={translate('MovieImportListSearchOnAddHelpText')}
                {...searchOnAdd}
                onChange={handleInputChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('Monitored')}</FormLabel>
              <FormInputGroup
                type={inputTypes.CHECK}
                name="monitored"
                helpText={translate('MovieImportListMonitoredHelpText')}
                {...monitored}
                onChange={handleInputChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('MinimumAvailability')}</FormLabel>
              <FormInputGroup
                type={inputTypes.SELECT}
                name="minimumAvailability"
                values={availabilityValues}
                {...minimumAvailability}
                onChange={handleInputChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('RootFolder')}</FormLabel>
              <FormInputGroup
                type={inputTypes.SELECT}
                name="rootFolderId"
                values={rootFolderValues}
                helpText={translate('MovieImportListRootFolderHelpText')}
                {...rootFolderId}
                onChange={handleInputChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('QualityProfile')}</FormLabel>
              <FormInputGroup
                type={inputTypes.SELECT}
                name="qualityProfileId"
                values={qualityProfileValues}
                helpText={translate('MovieImportListQualityProfileHelpText')}
                {...qualityProfileId}
                onChange={handleInputChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('Tags')}</FormLabel>
              <FormInputGroup
                type={inputTypes.TAG}
                name="tags"
                helpText={translate('MovieImportListTagsHelpText')}
                {...tags}
                onChange={handleInputChange}
              />
            </FormGroup>

            {fields?.map((field) => (
              <ProviderFieldFormGroup
                key={field.name}
                advancedSettings={showAdvancedSettings}
                provider="importList"
                providerData={item}
                {...field}
                onChange={handleFieldChange}
              />
            ))}
          </Form>
        </ModalBody>

        <ModalFooter>
          {id && onDeletePress ? (
            <Button
              className={styles.deleteButton}
              kind={kinds.DANGER}
              onPress={onDeletePress}
            >
              {translate('Delete')}
            </Button>
          ) : null}

          <SpinnerErrorButton
            isSpinning={isTesting}
            error={saveError}
            onPress={testProvider}
          >
            {translate('Test')}
          </SpinnerErrorButton>

          <Button onPress={onModalClose}>{translate('Cancel')}</Button>

          <SpinnerErrorButton
            isSpinning={isSaving}
            error={saveError}
            onPress={saveProvider}
          >
            {translate('Save')}
          </SpinnerErrorButton>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default EditMovieImportListModal;
