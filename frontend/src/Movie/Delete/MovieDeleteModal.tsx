import React, { useCallback, useEffect, useState } from 'react';
import Alert from 'Components/Alert';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import Button from 'Components/Link/Button';
import SpinnerButton from 'Components/Link/SpinnerButton';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { inputTypes, kinds, sizes } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import { useDeleteMovie } from 'Movie/useMovies';
import { CheckInputChanged } from 'typings/inputs';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';

interface MovieDeleteModalProps {
  movie: Movie | null;
  isOpen: boolean;
  onModalClose: () => void;
}

function MovieDeleteModal({
  movie,
  isOpen,
  onModalClose,
}: MovieDeleteModalProps) {
  const [deleteFiles, setDeleteFiles] = useState(false);
  const movieId = movie?.id ?? 0;

  useEffect(() => {
    if (isOpen) {
      setDeleteFiles(false);
    }
  }, [isOpen, movieId]);

  const { deleteMovie, isDeleting, deleteError } = useDeleteMovie(
    movieId,
    deleteFiles,
    onModalClose
  );

  const handleDeleteFilesChange = useCallback(
    ({ value }: CheckInputChanged) => {
      setDeleteFiles(value);
    },
    []
  );

  const handleDeletePress = useCallback(() => {
    if (!movie || isDeleting) {
      return;
    }

    deleteMovie();
  }, [deleteMovie, isDeleting, movie]);

  return (
    <Modal isOpen={isOpen} size={sizes.MEDIUM} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>
          {translate('MovieDeleteTitle', {
            title: movie?.title ?? '',
          })}
        </ModalHeader>

        <ModalBody>
          <Alert kind={kinds.INFO}>
            {translate('MovieDeleteRecordHelpText')}
          </Alert>

          {movie?.path ? (
            <Alert>
              {translate('MovieDeletePath', {
                path: movie.path,
              })}
            </Alert>
          ) : null}

          <FormGroup>
            <FormLabel>{translate('MovieDeleteFiles')}</FormLabel>

            <FormInputGroup
              type={inputTypes.CHECK}
              name="deleteFiles"
              value={deleteFiles}
              helpText={translate('MovieDeleteFilesHelpText')}
              kind={kinds.DANGER}
              onChange={handleDeleteFilesChange}
            />
          </FormGroup>

          {deleteFiles ? (
            <Alert kind={kinds.DANGER}>
              {translate('MovieDeleteFilesConfirmation', {
                path: movie?.path ?? '',
              })}
            </Alert>
          ) : null}

          {deleteError ? (
            <Alert kind={kinds.DANGER}>
              {getErrorMessage(deleteError) || translate('MovieDeleteFailed')}
            </Alert>
          ) : null}
        </ModalBody>

        <ModalFooter>
          <Button isDisabled={isDeleting} onPress={onModalClose}>
            {translate('Cancel')}
          </Button>

          <SpinnerButton
            kind={kinds.DANGER}
            isSpinning={isDeleting}
            onPress={handleDeletePress}
          >
            {translate('Delete')}
          </SpinnerButton>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default MovieDeleteModal;
