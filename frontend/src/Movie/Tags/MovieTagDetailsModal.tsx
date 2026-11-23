import React from 'react';
import Modal from 'Components/Modal/Modal';
import { sizes } from 'Helpers/Props';
import MovieTagDetailsModalContent from './MovieTagDetailsModalContent';

interface Props {
  isOpen: boolean;
  id: number;
  label: string;
  onModalClose: () => void;
  onDeletePress: () => void;
}

function MovieTagDetailsModal({
  isOpen,
  id,
  label,
  onModalClose,
  onDeletePress,
}: Props) {
  return (
    <Modal size={sizes.SMALL} isOpen={isOpen} onModalClose={onModalClose}>
      <MovieTagDetailsModalContent
        id={id}
        label={label}
        onModalClose={onModalClose}
        onDeletePress={onDeletePress}
      />
    </Modal>
  );
}

export default MovieTagDetailsModal;
