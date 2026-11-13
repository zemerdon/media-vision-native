import React from 'react';
import Modal from 'Components/Modal/Modal';
import NativeBackupImportModalContent from './NativeBackupImportModalContent';

interface Props {
  isOpen: boolean;
  onModalClose: () => void;
  sourceManager: 'Sonarr' | 'Radarr';
}

function NativeBackupImportModal({ isOpen, onModalClose, sourceManager }: Props) {
  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <NativeBackupImportModalContent onModalClose={onModalClose} sourceManager={sourceManager} />
    </Modal>
  );
}

export default NativeBackupImportModal;
