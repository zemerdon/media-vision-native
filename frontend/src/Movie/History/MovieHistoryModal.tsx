import React from 'react';
import Modal from 'Components/Modal/Modal';
import { sizes } from 'Helpers/Props';
import MovieHistoryModalContent from './MovieHistoryModalContent';

interface Props {
  isOpen: boolean;
  movieId: number;
  onModalClose: () => void;
}

function MovieHistoryModal({ isOpen, movieId, onModalClose }: Props) {
  return (
    <Modal
      isOpen={isOpen}
      size={sizes.EXTRA_EXTRA_LARGE}
      onModalClose={onModalClose}
    >
      <MovieHistoryModalContent movieId={movieId} onModalClose={onModalClose} />
    </Modal>
  );
}

export default MovieHistoryModal;
