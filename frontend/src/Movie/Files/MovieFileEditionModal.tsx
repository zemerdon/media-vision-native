import React, { useCallback, useEffect, useState } from 'react';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import Button from 'Components/Link/Button';
import SpinnerErrorButton from 'Components/Link/SpinnerErrorButton';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { inputTypes, sizes } from 'Helpers/Props';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import { MovieFile, useUpdateMovieFileEdition } from './useMovieFileActions';

interface Props {
  file: MovieFile;
  isOpen: boolean;
  onModalClose: () => void;
}

function MovieFileEditionModal({ file, isOpen, onModalClose }: Props) {
  const [edition, setEdition] = useState(file.edition ?? '');

  useEffect(() => {
    setEdition(file.edition ?? '');
  }, [file]);

  const {
    updateMovieFileEdition,
    isUpdatingMovieFileEdition,
    updateMovieFileEditionError,
  } = useUpdateMovieFileEdition(file.id, onModalClose);

  const handleEditionChange = useCallback(({ value }: InputChanged<string>) => {
    setEdition(value);
  }, []);

  const handleSave = useCallback(() => {
    const normalized = edition.trim();

    updateMovieFileEdition({
      edition: normalized.length ? normalized : null,
    });
  }, [edition, updateMovieFileEdition]);

  return (
    <Modal
      isOpen={isOpen}
      size={sizes.MEDIUM}
      closeOnBackgroundClick={!isUpdatingMovieFileEdition}
      onModalClose={onModalClose}
    >
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>
          {translate('Edit')} {translate('Edition')} - {file.relativePath}
        </ModalHeader>

        <ModalBody>
          <FormGroup>
            <FormLabel>{translate('Edition')}</FormLabel>
            <FormInputGroup
              type={inputTypes.TEXT}
              name="edition"
              value={edition}
              onChange={handleEditionChange}
            />
          </FormGroup>
        </ModalBody>

        <ModalFooter>
          <Button
            isDisabled={isUpdatingMovieFileEdition}
            onPress={onModalClose}
          >
            {translate('Cancel')}
          </Button>

          <SpinnerErrorButton
            isSpinning={isUpdatingMovieFileEdition}
            error={updateMovieFileEditionError}
            onPress={handleSave}
          >
            {translate('Save')}
          </SpinnerErrorButton>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default MovieFileEditionModal;
