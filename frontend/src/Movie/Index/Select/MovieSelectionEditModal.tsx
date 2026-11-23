import React, { useCallback, useMemo, useState } from 'react';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import Button from 'Components/Link/Button';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { kinds } from 'Helpers/Props';
import { getMovieAvailabilityOptions } from 'Movie/Availability/MovieAvailability';
import { MovieAvailability } from 'Movie/Movie';
import { useMovieQualityProfiles } from 'Movie/Quality/useMovieQualityProfiles';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';

interface Props {
  isOpen: boolean;
  onSave: (payload: {
    monitored?: boolean;
    minimumAvailability?: MovieAvailability;
    qualityProfileId?: number;
  }) => void;
  onModalClose: () => void;
}

const NO_CHANGE = 'noChange';

function MovieSelectionEditModal({ isOpen, onSave, onModalClose }: Props) {
  const [monitored, setMonitored] = useState(NO_CHANGE);
  const [minimumAvailability, setMinimumAvailability] = useState(NO_CHANGE);
  const [qualityProfileId, setQualityProfileId] = useState(NO_CHANGE);
  const { data: profiles } = useMovieQualityProfiles();

  const monitoredOptions = useMemo<SelectInputOption[]>(
    () => [
      { key: NO_CHANGE, value: translate('NoChange') },
      { key: 'monitored', value: translate('Monitored') },
      { key: 'unmonitored', value: translate('Unmonitored') },
    ],
    []
  );

  const availabilityOptions = useMemo(
    () => getMovieAvailabilityOptions(true),
    []
  );

  const profileOptions = useMemo<SelectInputOption[]>(
    () => [
      { key: NO_CHANGE, value: translate('NoChange') },
      ...profiles.map((profile) => ({
        key: String(profile.id),
        value: profile.name,
      })),
    ],
    [profiles]
  );

  const onMonitoredChange = useCallback(({ value }: InputChanged<string>) => {
    setMonitored(value);
  }, []);

  const onProfileChange = useCallback(({ value }: InputChanged<string>) => {
    setQualityProfileId(value);
  }, []);

  const onMinimumAvailabilityChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setMinimumAvailability(value);
    },
    []
  );

  const onApply = useCallback(() => {
    const payload: {
      monitored?: boolean;
      minimumAvailability?: MovieAvailability;
      qualityProfileId?: number;
    } = {};

    if (monitored !== NO_CHANGE) {
      payload.monitored = monitored === 'monitored';
    }

    if (minimumAvailability !== NO_CHANGE) {
      payload.minimumAvailability = minimumAvailability as MovieAvailability;
    }

    if (qualityProfileId !== NO_CHANGE) {
      payload.qualityProfileId = Number(qualityProfileId);
    }

    onSave(payload);
  }, [minimumAvailability, monitored, onSave, qualityProfileId]);

  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>{translate('EditSelectedMovies')}</ModalHeader>
        <ModalBody>
          <div>{translate('Monitored')}</div>
          <SelectInput<string>
            name="monitored"
            value={monitored}
            values={monitoredOptions}
            onChange={onMonitoredChange}
          />

          <div style={{ marginTop: '20px' }}>
            {translate('MinimumAvailability')}
          </div>
          <SelectInput<string>
            name="minimumAvailability"
            value={minimumAvailability}
            values={availabilityOptions}
            onChange={onMinimumAvailabilityChange}
          />

          <div style={{ marginTop: '20px' }}>{translate('QualityProfile')}</div>
          <SelectInput<string>
            name="qualityProfileId"
            value={qualityProfileId}
            values={profileOptions}
            onChange={onProfileChange}
          />
        </ModalBody>
        <ModalFooter>
          <Button onPress={onModalClose}>{translate('Cancel')}</Button>
          <Button kind={kinds.PRIMARY} onPress={onApply}>
            {translate('ApplyChanges')}
          </Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default MovieSelectionEditModal;
