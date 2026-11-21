import React, { useMemo } from 'react';
import Alert from 'Components/Alert';
import Button from 'Components/Link/Button';
import SpinnerButton from 'Components/Link/SpinnerButton';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { kinds } from 'Helpers/Props';
import { useMovies } from 'Movie/useMovies';
import translate from 'Utilities/String/translate';
import styles from './MovieSelectionOrganizeModal.css';

interface Props {
  isOpen: boolean;
  movieIds: number[];
  isRenaming: boolean;
  onConfirm: () => void;
  onModalClose: () => void;
}

function MovieSelectionOrganizeModal({
  isOpen,
  movieIds,
  isRenaming,
  onConfirm,
  onModalClose,
}: Props) {
  const { data: movies } = useMovies();

  const movieTitles = useMemo(() => {
    const selected = movies
      .filter((movie) => movieIds.includes(movie.id))
      .sort((left, right) =>
        (left.sortTitle || left.title).localeCompare(
          right.sortTitle || right.title
        )
      );

    return selected.map((movie) => movie.title);
  }, [movieIds, movies]);

  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>
          {translate('OrganizeSelectedMoviesModalHeader')}
        </ModalHeader>

        <ModalBody>
          <Alert>{translate('OrganizeSelectedMoviesModalAlert')}</Alert>

          <div className={styles.message}>
            {translate('OrganizeSelectedMoviesModalConfirmation', {
              count: movieTitles.length,
            })}
          </div>

          <ul>
            {movieTitles.map((title) => (
              <li key={title}>{title}</li>
            ))}
          </ul>
        </ModalBody>

        <ModalFooter>
          <Button isDisabled={isRenaming} onPress={onModalClose}>
            {translate('Cancel')}
          </Button>

          <SpinnerButton
            kind={kinds.DANGER}
            isSpinning={isRenaming}
            isDisabled={!movieTitles.length}
            onPress={onConfirm}
          >
            {translate('Organize')}
          </SpinnerButton>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default MovieSelectionOrganizeModal;
