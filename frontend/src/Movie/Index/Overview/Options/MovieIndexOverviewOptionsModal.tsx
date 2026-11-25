import React from 'react';
import Modal from 'Components/Modal/Modal';
import MovieIndexOverviewOptionsModalContent from './MovieIndexOverviewOptionsModalContent';

interface Props {
  isOpen: boolean;
  onModalClose(...args: unknown[]): void;
}

function MovieIndexOverviewOptionsModal({ isOpen, onModalClose }: Props) {
  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <MovieIndexOverviewOptionsModalContent onModalClose={onModalClose} />
    </Modal>
  );
}

export default MovieIndexOverviewOptionsModal;
