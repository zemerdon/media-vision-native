import React from 'react';
import Modal from 'Components/Modal/Modal';
import MovieParseModalContent from './MovieParseModalContent';

interface Props {
  isOpen: boolean;
  onModalClose: () => void;
}

function MovieParseModal({ isOpen, onModalClose }: Props) {
  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <MovieParseModalContent onModalClose={onModalClose} />
    </Modal>
  );
}

export default MovieParseModal;
