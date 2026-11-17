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
import { inputTypes, kinds, sizes } from 'Helpers/Props';
import { useShowAdvancedSettings } from 'Settings/advancedSettingsStore';
import styles from 'Settings/Notifications/Notifications/EditNotificationModalContent.css';
import { SelectedSchema } from 'Settings/useProviderSchema';
import { EnhancedSelectInputChanged, InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import MovieNotificationEventItems from './MovieNotificationEventItems';
import { useManageMovieConnection } from './useMovieConnections';

interface EditMovieConnectionModalProps {
  id?: number;
  selectedSchema?: SelectedSchema;
  isOpen: boolean;
  onModalClose: () => void;
  onDeletePress?: () => void;
}

function EditMovieConnectionModal({
  id,
  selectedSchema,
  isOpen,
  onModalClose,
  onDeletePress,
}: EditMovieConnectionModalProps) {
  const showAdvancedSettings = useShowAdvancedSettings();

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
  } = useManageMovieConnection(id, selectedSchema);

  const wasSaving = usePrevious(isSaving);

  const { implementationName = '', name, tags, fields, message } = item;

  const handleInputChange = useCallback(
    (change: InputChanged) => {
      // @ts-expect-error InputChanged does not preserve provider keys.
      updateValue(change.name, change.value);
    },
    [updateValue]
  );

  const handleFieldChange = useCallback(
    ({
      name: fieldName,
      value,
      additionalProperties,
    }: EnhancedSelectInputChanged<unknown>) => {
      updateFieldValue({
        [fieldName]: value,
        ...additionalProperties,
      });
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
          {id
            ? translate('EditConnectionImplementation', {
                implementationName,
              })
            : translate('AddConnectionImplementation', {
                implementationName,
              })}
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
              <FormLabel>{translate('Name')}</FormLabel>

              <FormInputGroup
                type={inputTypes.TEXT}
                name="name"
                {...name}
                onChange={handleInputChange}
              />
            </FormGroup>

            <MovieNotificationEventItems
              item={item}
              onInputChange={handleInputChange}
            />

            <FormGroup>
              <FormLabel>{translate('Tags')}</FormLabel>
              <FormInputGroup
                type={inputTypes.TAG}
                name="tags"
                helpText={translate('MovieNotificationTagsHelpText')}
                {...tags}
                onChange={handleInputChange}
              />
            </FormGroup>

            {fields?.map((field) => (
              <ProviderFieldFormGroup
                key={field.name}
                {...field}
                advancedSettings={showAdvancedSettings}
                provider="notification"
                providerData={item}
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

export default EditMovieConnectionModal;
