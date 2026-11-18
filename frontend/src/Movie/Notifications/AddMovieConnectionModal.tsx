import React, { useCallback } from 'react';
import Alert from 'Components/Alert';
import Card from 'Components/Card';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { kinds } from 'Helpers/Props';
import styles from 'Settings/Notifications/Notifications/AddNotificationModalContent.css';
import { SelectedSchema } from 'Settings/useProviderSchema';
import translate from 'Utilities/String/translate';
import {
  MovieNotificationModel,
  useMovieConnectionSchema,
} from './useMovieConnections';

interface MovieConnectionSchemaCardProps {
  item: MovieNotificationModel;
  onSelect: (schema: SelectedSchema) => void;
}

function MovieConnectionSchemaCard({
  item,
  onSelect,
}: MovieConnectionSchemaCardProps) {
  const handlePress = useCallback(() => {
    onSelect({
      implementation: item.implementation,
      implementationName: item.implementationName,
    });
  }, [item.implementation, item.implementationName, onSelect]);

  return (
    <Card aria-label={item.implementationName} onPress={handlePress}>
      {item.implementationName}
    </Card>
  );
}

interface AddMovieConnectionModalProps {
  isOpen: boolean;
  onSelect: (schema: SelectedSchema) => void;
  onModalClose: () => void;
}

function AddMovieConnectionModal({
  isOpen,
  onSelect,
  onModalClose,
}: AddMovieConnectionModalProps) {
  const { isSchemaLoading, isSchemaFetched, schemaError, schema } =
    useMovieConnectionSchema(isOpen);

  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>{translate('AddConnection')}</ModalHeader>

        <ModalBody>
          {isSchemaLoading && !isSchemaFetched ? <LoadingIndicator /> : null}

          {!isSchemaLoading && schemaError ? (
            <Alert kind={kinds.DANGER}>{translate('AddConnectionError')}</Alert>
          ) : null}

          {isSchemaFetched && !schemaError ? (
            <div className={styles.notifications}>
              {schema.map((item) => (
                <MovieConnectionSchemaCard
                  key={item.implementation}
                  item={item}
                  onSelect={onSelect}
                />
              ))}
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

export default AddMovieConnectionModal;
