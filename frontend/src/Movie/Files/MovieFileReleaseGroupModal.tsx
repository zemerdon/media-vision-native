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
import {
  MovieFile,
  useUpdateMovieFileReleaseGroup,
} from './useMovieFileActions';

interface Props {
  file: MovieFile;
  isOpen: boolean;
  onModalClose: () => void;
}

function MovieFileReleaseGroupModal({ file, isOpen, onModalClose }: Props) {
  const [releaseGroup, setReleaseGroup] = useState(file.releaseGroup ?? '');

  useEffect(() => {
    setReleaseGroup(file.releaseGroup ?? '');
  }, [file]);

  const {
    updateMovieFileReleaseGroup,
    isUpdatingMovieFileReleaseGroup,
    updateMovieFileReleaseGroupError,
  } = useUpdateMovieFileReleaseGroup(file.id, onModalClose);

  const handleReleaseGroupChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setReleaseGroup(value);
    },
    []
  );

  const handleSave = useCallback(() => {
    const normalized = releaseGroup.trim();

    updateMovieFileReleaseGroup({
      releaseGroup: normalized.length ? normalized : null,
    });
  }, [releaseGroup, updateMovieFileReleaseGroup]);

  return (
    <Modal
      isOpen={isOpen}
      size={sizes.MEDIUM}
      closeOnBackgroundClick={!isUpdatingMovieFileReleaseGroup}
      onModalClose={onModalClose}
    >
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>
          {translate('Edit')} {translate('ReleaseGroup')} - {file.relativePath}
        </ModalHeader>

        <ModalBody>
          <FormGroup>
            <FormLabel>{translate('ReleaseGroup')}</FormLabel>
            <FormInputGroup
              type={inputTypes.TEXT}
              name="releaseGroup"
              value={releaseGroup}
              onChange={handleReleaseGroupChange}
            />
          </FormGroup>
        </ModalBody>

        <ModalFooter>
          <Button
            isDisabled={isUpdatingMovieFileReleaseGroup}
            onPress={onModalClose}
          >
            {translate('Cancel')}
          </Button>

          <SpinnerErrorButton
            isSpinning={isUpdatingMovieFileReleaseGroup}
            error={updateMovieFileReleaseGroupError}
            onPress={handleSave}
          >
            {translate('Save')}
          </SpinnerErrorButton>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default MovieFileReleaseGroupModal;
