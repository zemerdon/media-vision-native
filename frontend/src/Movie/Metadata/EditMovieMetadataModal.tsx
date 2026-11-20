import React, { useCallback, useEffect } from 'react';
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
import { inputTypes, sizes } from 'Helpers/Props';
import { useShowAdvancedSettings } from 'Settings/advancedSettingsStore';
import styles from 'Settings/Metadata/Metadata/EditMetadataModalContent.css';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import { MovieMetadataModel, useManageMovieMetadata } from './useMovieMetadata';

interface EditMovieMetadataModalProps {
  id: number;
  isOpen: boolean;
  onModalClose: () => void;
}

function EditMovieMetadataModal({
  id,
  isOpen,
  onModalClose,
}: EditMovieMetadataModalProps) {
  const advancedSettings = useShowAdvancedSettings();
  const {
    item,
    updateValue,
    updateFieldValue,
    saveProvider,
    isSaving,
    saveError,
    validationErrors,
    validationWarnings,
  } = useManageMovieMetadata(id);
  const wasSaving = usePrevious(isSaving);

  const { name, enable, fields, message } = item;

  const handleInputChange = useCallback(
    ({ name: inputName, value }: InputChanged) => {
      const key = inputName as keyof MovieMetadataModel;
      updateValue(key, value as MovieMetadataModel[typeof key]);
    },
    [updateValue]
  );

  const handleFieldChange = useCallback(
    ({ name: fieldName, value }: InputChanged) => {
      updateFieldValue?.({ [fieldName]: value });
    },
    [updateFieldValue]
  );

  useEffect(() => {
    if (wasSaving && !isSaving && !saveError) {
      onModalClose();
    }
  }, [isSaving, wasSaving, saveError, onModalClose]);

  return (
    <Modal size={sizes.MEDIUM} isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>
          {translate('EditMetadata', { metadataType: name.value })}
        </ModalHeader>

        <ModalBody>
          <Form
            validationErrors={validationErrors}
            validationWarnings={validationWarnings}
          >
            {message ? (
              <Alert className={styles.message} kind={message.value.type}>
                {message.value.message}
              </Alert>
            ) : null}

            <FormGroup>
              <FormLabel>{translate('Enable')}</FormLabel>

              <FormInputGroup
                type={inputTypes.CHECK}
                name="enable"
                helpText={translate('EnableMovieMetadataHelpText')}
                {...enable}
                onChange={handleInputChange}
              />
            </FormGroup>

            {fields.map((field) => (
              <ProviderFieldFormGroup
                key={field.name}
                advancedSettings={advancedSettings}
                provider="metadata"
                {...field}
                isDisabled={!enable.value}
                onChange={handleFieldChange}
              />
            ))}
          </Form>
        </ModalBody>

        <ModalFooter>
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

export default EditMovieMetadataModal;
