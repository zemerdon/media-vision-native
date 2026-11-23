import React, { useCallback } from 'react';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import { EnhancedSelectInputValue } from 'Components/Form/Select/EnhancedSelectInput';
import Button from 'Components/Link/Button';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { inputTypes } from 'Helpers/Props';
import {
  setMovieOverviewOptions,
  useMovieOverviewOptions,
} from 'Movie/movieOptionsStore';
import translate from 'Utilities/String/translate';

const posterSizeOptions: EnhancedSelectInputValue<string>[] = [
  {
    key: 'small',
    get value() {
      return translate('Small');
    },
  },
  {
    key: 'medium',
    get value() {
      return translate('Medium');
    },
  },
  {
    key: 'large',
    get value() {
      return translate('Large');
    },
  },
];

interface Props {
  onModalClose(...args: unknown[]): void;
}

function MovieIndexOverviewOptionsModalContent({ onModalClose }: Props) {
  const options = useMovieOverviewOptions();

  const onOptionChange = useCallback(
    ({ name, value }: { name: string; value: unknown }) => {
      setMovieOverviewOptions({ [name]: value });
    },
    []
  );

  const checks = [
    ['detailedProgressBar', 'DetailedProgressBar'],
    ['showMonitored', 'ShowMonitored'],
    ['showQualityProfile', 'ShowQualityProfile'],
    ['showYear', 'Year'],
    ['showAdded', 'ShowDateAdded'],
    ['showFileCount', 'Files'],
    ['showPath', 'ShowPath'],
    ['showSizeOnDisk', 'ShowSizeOnDisk'],
    ['showTags', 'ShowTags'],
    ['showSearchAction', 'ShowSearch'],
  ] as const;

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>{translate('OverviewOptions')}</ModalHeader>
      <ModalBody>
        <Form>
          <FormGroup>
            <FormLabel>{translate('PosterSize')}</FormLabel>
            <FormInputGroup
              type={inputTypes.SELECT}
              name="size"
              value={options.size}
              values={posterSizeOptions}
              onChange={onOptionChange}
            />
          </FormGroup>
          {checks.map(([name, label]) => (
            <FormGroup key={name}>
              <FormLabel>{translate(label)}</FormLabel>
              <FormInputGroup
                type={inputTypes.CHECK}
                name={name}
                value={options[name]}
                onChange={onOptionChange}
              />
            </FormGroup>
          ))}
        </Form>
      </ModalBody>
      <ModalFooter>
        <Button onPress={onModalClose}>{translate('Close')}</Button>
      </ModalFooter>
    </ModalContent>
  );
}

export default MovieIndexOverviewOptionsModalContent;
