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
import styles from 'Settings/ImportLists/ImportLists/ImportLists.css';
import { SelectedSchema } from 'Settings/useProviderSchema';
import translate from 'Utilities/String/translate';
import {
  MovieImportListModel,
  useMovieImportListSchema,
} from './useMovieImportLists';

interface MovieImportListSchemaCardProps {
  item: MovieImportListModel;
  onSelect: (schema: SelectedSchema) => void;
}

function MovieImportListSchemaCard({
  item,
  onSelect,
}: MovieImportListSchemaCardProps) {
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

interface AddMovieImportListModalProps {
  isOpen: boolean;
  onSelect: (schema: SelectedSchema) => void;
  onModalClose: () => void;
}

function AddMovieImportListModal({
  isOpen,
  onSelect,
  onModalClose,
}: AddMovieImportListModalProps) {
  const { isSchemaLoading, isSchemaFetched, schemaError, schema } =
    useMovieImportListSchema(isOpen);

  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>{translate('AddImportList')}</ModalHeader>

        <ModalBody>
          {isSchemaLoading ? <LoadingIndicator /> : null}

          {!isSchemaLoading && schemaError ? (
            <Alert kind={kinds.DANGER}>{translate('AddListError')}</Alert>
          ) : null}

          {isSchemaFetched && !schemaError ? (
            <div className={styles.lists}>
              {schema.map((item) => (
                <MovieImportListSchemaCard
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

export default AddMovieImportListModal;
