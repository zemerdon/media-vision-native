import React from 'react';
import Button from 'Components/Link/Button';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import translate from 'Utilities/String/translate';
import styles from './LogsTableDetailsModal.css';

interface LogsTableDetailsModalProps {
  isOpen: boolean;
  message: string;
  exception?: string;
  time: string;
  level: string;
  logger: string;
  onModalClose: () => void;
}

function explainRecordedEvent(message: string) {
  if (message.includes('Skipped unsafe IMDb episode refresh')) {
    return 'Episode identities could not be verified across the configured providers. Media Vision preserved the existing episode/file links rather than guessing.';
  }

  if (message.includes('CustomFormatCutoff')) {
    return 'The existing file meets the assigned Custom Format cutoff, so this replacement is not an allowed upgrade.';
  }

  if (message.includes('127.0.0.1:1')) {
    return 'An optional metadata service has no configured endpoint. This placeholder is not the main Media Vision API.';
  }

  if (message.includes('does not exist')) {
    return 'The requested catalogue record no longer exists or its ID is stale. Refresh the page and check whether the title was removed or changed.';
  }

  if (message.includes('path does not exist')) {
    return 'An input location was missing or inaccessible. Review the path and permissions without deleting files.';
  }

  return 'This is the component message recorded at the time of the event. The raw detail below is authoritative; no further cause was established.';
}

function LogsTableDetailsModal({
  isOpen,
  message,
  exception,
  time,
  level,
  logger,
  onModalClose,
}: LogsTableDetailsModalProps) {
  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>{translate('Details')}</ModalHeader>

        <ModalBody>
          <div>
            <strong>Severity:</strong> {level}
          </div>
          <div>
            <strong>When:</strong> {new Date(time).toLocaleString()}
          </div>
          <div>
            <strong>Component:</strong> {logger}
          </div>
          <div>
            <strong>What this means</strong>
            <p>{explainRecordedEvent(message)}</p>
          </div>
          <div>{translate('Message')}</div>

          <pre className={styles.detailsText} tabIndex={0}>
            {message}
          </pre>

          {exception ? (
            <div>
              <div>{translate('Exception')}</div>
              <pre className={styles.detailsText} tabIndex={0}>
                {exception}
              </pre>
            </div>
          ) : null}
        </ModalBody>

        <ModalFooter>
          <Button onPress={onModalClose}>{translate('Close')}</Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default LogsTableDetailsModal;
