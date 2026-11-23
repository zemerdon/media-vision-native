import React from 'react';
import Modal from 'Components/Modal/Modal';
import { sizes } from 'Helpers/Props';
import EditMovieImportListExclusionModalContent from './EditMovieImportListExclusionModalContent';

interface Props {
  id?: number;
  imdbId?: string;
  tmdbId?: number;
  title?: string;
  year?: number;
  isOpen: boolean;
  onModalClose: () => void;
  onDeletePress?: () => void;
}

function EditMovieImportListExclusionModal(props: Props) {
  const { isOpen, onModalClose, ...otherProps } = props;

  return (
    <Modal size={sizes.MEDIUM} isOpen={isOpen} onModalClose={onModalClose}>
      <EditMovieImportListExclusionModalContent
        {...otherProps}
        onModalClose={onModalClose}
      />
    </Modal>
  );
}

export default EditMovieImportListExclusionModal;
