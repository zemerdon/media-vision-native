import React, { useCallback, useMemo, useState } from 'react';
import FormInputGroup from 'Components/Form/FormInputGroup';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import Button from 'Components/Link/Button';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { inputTypes, kinds } from 'Helpers/Props';
import MovieTagApiProvider from 'Movie/Tags/MovieTagApiProvider';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';

interface Props {
  isOpen: boolean;
  onApply: (tags: number[], applyTags: 'add' | 'remove' | 'replace') => void;
  onModalClose: () => void;
}

function MovieSelectionTagsModalContent({
  onApply,
  onModalClose,
}: Omit<Props, 'isOpen'>) {
  const [tags, setTags] = useState<number[]>([]);
  const [applyTags, setApplyTags] = useState<'add' | 'remove' | 'replace'>(
    'add'
  );

  const applyOptions = useMemo<SelectInputOption[]>(
    () => [
      { key: 'add', value: translate('Add') },
      { key: 'remove', value: translate('Remove') },
      { key: 'replace', value: translate('Replace') },
    ],
    []
  );

  const onTagsChange = useCallback(({ value }: InputChanged<number[]>) => {
    setTags(value);
  }, []);

  const onApplyTagsChange = useCallback(({ value }: InputChanged<string>) => {
    setApplyTags(value as 'add' | 'remove' | 'replace');
  }, []);

  const onApplyPress = useCallback(() => {
    onApply(tags, applyTags);
  }, [applyTags, onApply, tags]);

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>{translate('Tags')}</ModalHeader>
      <ModalBody>
        <FormInputGroup
          type={inputTypes.TAG}
          name="tags"
          value={tags}
          onChange={onTagsChange}
        />
        <div style={{ marginTop: '20px' }}>{translate('ApplyTags')}</div>
        <SelectInput<string>
          name="applyTags"
          value={applyTags}
          values={applyOptions}
          onChange={onApplyTagsChange}
        />
      </ModalBody>
      <ModalFooter>
        <Button onPress={onModalClose}>{translate('Cancel')}</Button>
        <Button kind={kinds.PRIMARY} onPress={onApplyPress}>
          {translate('Apply')}
        </Button>
      </ModalFooter>
    </ModalContent>
  );
}

function MovieSelectionTagsModal({ isOpen, onApply, onModalClose }: Props) {
  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <MovieTagApiProvider>
        <MovieSelectionTagsModalContent
          onApply={onApply}
          onModalClose={onModalClose}
        />
      </MovieTagApiProvider>
    </Modal>
  );
}

export default MovieSelectionTagsModal;
