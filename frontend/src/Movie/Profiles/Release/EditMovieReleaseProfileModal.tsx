import React, { useCallback, useState } from 'react';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import Modal from 'Components/Modal/Modal';
import { kinds } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import EditMovieReleaseProfileModalContent from './EditMovieReleaseProfileModalContent';
import { useDeleteMovieReleaseProfile } from './useMovieReleaseProfiles';

interface Props {
  id?: number;
  isOpen: boolean;
  onModalClose: () => void;
}

function EditMovieReleaseProfileModal({ id, isOpen, onModalClose }: Props) {
  const [isDeleteModalOpen, setIsDeleteModalOpen] = useState(false);
  const { deleteMovieReleaseProfile } = useDeleteMovieReleaseProfile(id ?? 0);

  const handleDeletePress = useCallback(() => {
    setIsDeleteModalOpen(true);
  }, []);

  const handleDeleteCancel = useCallback(() => {
    setIsDeleteModalOpen(false);
  }, []);

  const handleDeleteConfirm = useCallback(() => {
    deleteMovieReleaseProfile();
    setIsDeleteModalOpen(false);
    onModalClose();
  }, [deleteMovieReleaseProfile, onModalClose]);

  return (
    <>
      <Modal isOpen={isOpen} onModalClose={onModalClose}>
        <EditMovieReleaseProfileModalContent
          id={id}
          onModalClose={onModalClose}
          onDeleteReleaseProfilePress={id ? handleDeletePress : undefined}
        />
      </Modal>

      <ConfirmModal
        isOpen={isDeleteModalOpen}
        kind={kinds.DANGER}
        title={translate('DeleteReleaseProfile')}
        message={translate('DeleteReleaseProfileMessageText', {
          name: id ?? '',
        })}
        confirmLabel={translate('Delete')}
        onConfirm={handleDeleteConfirm}
        onCancel={handleDeleteCancel}
      />
    </>
  );
}

export default EditMovieReleaseProfileModal;
