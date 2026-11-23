import React, { useCallback, useMemo, useState } from 'react';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import Button from 'Components/Link/Button';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { kinds } from 'Helpers/Props';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';

interface Props {
  isOpen: boolean;
  onSave: (monitored: boolean) => void;
  onModalClose: () => void;
}

function MovieSelectionMonitoringModal({
  isOpen,
  onSave,
  onModalClose,
}: Props) {
  const [value, setValue] = useState('monitored');

  const values = useMemo<SelectInputOption[]>(
    () => [
      { key: 'monitored', value: translate('Monitored') },
      { key: 'unmonitored', value: translate('Unmonitored') },
    ],
    []
  );

  const onChange = useCallback(({ value }: InputChanged<string>) => {
    setValue(value);
  }, []);

  const onApply = useCallback(() => {
    onSave(value === 'monitored');
  }, [onSave, value]);

  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>{translate('UpdateMonitoring')}</ModalHeader>
        <ModalBody>
          <SelectInput<string>
            name="monitoring"
            value={value}
            values={values}
            onChange={onChange}
          />
        </ModalBody>
        <ModalFooter>
          <Button onPress={onModalClose}>{translate('Cancel')}</Button>
          <Button kind={kinds.PRIMARY} onPress={onApply}>
            {translate('Apply')}
          </Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default MovieSelectionMonitoringModal;
