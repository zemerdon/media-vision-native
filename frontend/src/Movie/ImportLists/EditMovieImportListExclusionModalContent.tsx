import React, { useCallback, useEffect } from 'react';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import Button from 'Components/Link/Button';
import SpinnerErrorButton from 'Components/Link/SpinnerErrorButton';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { inputTypes, kinds } from 'Helpers/Props';
import styles from 'Settings/ImportLists/ImportListExclusions/EditImportListExclusionModalContent.css';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import { useManageMovieImportListExclusion } from './useMovieImportListExclusions';

interface Props {
  id?: number;
  imdbId?: string;
  tmdbId?: number;
  title?: string;
  year?: number;
  onModalClose: () => void;
  onDeletePress?: () => void;
}

function EditMovieImportListExclusionModalContent({
  id,
  imdbId: existingImdbId,
  tmdbId: existingTmdbId,
  title: existingTitle,
  year: existingYear,
  onModalClose,
  onDeletePress,
}: Props) {
  const {
    item,
    isSaving,
    saveError,
    validationErrors,
    validationWarnings,
    updateValue,
    save,
  } = useManageMovieImportListExclusion({
    id,
    imdbId: existingImdbId,
    tmdbId: existingTmdbId,
    title: existingTitle,
    year: existingYear,
  });

  const { title, imdbId, year } = item;
  const wasSaving = usePrevious(isSaving);

  useEffect(() => {
    if (wasSaving && !isSaving && !saveError) {
      onModalClose();
    }
  }, [isSaving, onModalClose, saveError, wasSaving]);

  const handleInputChange = useCallback(
    ({ name, value }: InputChanged) => {
      updateValue(name, value);
    },
    [updateValue]
  );

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>
        {id
          ? translate('EditMovieImportListExclusion')
          : translate('AddMovieImportListExclusion')}
      </ModalHeader>

      <ModalBody>
        <Form
          validationErrors={validationErrors}
          validationWarnings={validationWarnings}
        >
          <FormGroup>
            <FormLabel>{translate('Title')}</FormLabel>
            <FormInputGroup
              type={inputTypes.TEXT}
              name="title"
              helpText={translate('MovieTitleToExcludeHelpText')}
              {...title}
              onChange={handleInputChange}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('ImdbId')}</FormLabel>
            <FormInputGroup
              type={inputTypes.TEXT}
              name="imdbId"
              helpText={translate('ImdbIdExcludeHelpText')}
              {...imdbId}
              onChange={handleInputChange}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('Year')}</FormLabel>
            <FormInputGroup
              type={inputTypes.NUMBER}
              name="year"
              helpText={translate('MovieYearToExcludeHelpText')}
              {...year}
              onChange={handleInputChange}
            />
          </FormGroup>
        </Form>
      </ModalBody>

      <ModalFooter>
        {id ? (
          <Button
            className={styles.deleteButton}
            kind={kinds.DANGER}
            onPress={onDeletePress}
          >
            {translate('Delete')}
          </Button>
        ) : null}

        <Button onPress={onModalClose}>{translate('Cancel')}</Button>

        <SpinnerErrorButton
          isSpinning={isSaving}
          error={saveError}
          onPress={save}
        >
          {translate('Save')}
        </SpinnerErrorButton>
      </ModalFooter>
    </ModalContent>
  );
}

export default EditMovieImportListExclusionModalContent;
