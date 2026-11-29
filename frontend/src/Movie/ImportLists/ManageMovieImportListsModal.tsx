import React from 'react';
import Modal from 'Components/Modal/Modal';
import { sizes } from 'Helpers/Props';
import ManageMovieImportListsModalContent from './ManageMovieImportListsModalContent';

interface Props {
  isOpen: boolean;
  onModalClose: () => void;
}

function ManageMovieImportListsModal({ isOpen, onModalClose }: Props) {
  return (
    <Modal
      isOpen={isOpen}
      size={sizes.EXTRA_EXTRA_LARGE}
      onModalClose={onModalClose}
    >
      <ManageMovieImportListsModalContent onModalClose={onModalClose} />
    </Modal>
  );
}

export default ManageMovieImportListsModal;
