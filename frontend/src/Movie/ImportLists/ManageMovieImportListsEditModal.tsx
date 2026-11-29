import React, { useCallback, useMemo, useState } from 'react';
import FormGroup from 'Components/Form/FormGroup';
import FormLabel from 'Components/Form/FormLabel';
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
import { useMovieRootFolders } from 'Movie/RootFolder/useMovieRootFolders';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';

interface Props {
  isOpen: boolean;
  onSave: (payload: Record<string, unknown>) => void;
  onModalClose: () => void;
}

const NO_CHANGE = 'noChange';

function ManageMovieImportListsEditModal({
  isOpen,
  onSave,
  onModalClose,
}: Props) {
  const { data: rootFolders } = useMovieRootFolders();
  const { data: qualityProfiles } = useMovieQualityProfiles();
  const [enabled, setEnabled] = useState(NO_CHANGE);
  const [automaticAdd, setAutomaticAdd] = useState(NO_CHANGE);
  const [searchOnAdd, setSearchOnAdd] = useState(NO_CHANGE);
  const [monitored, setMonitored] = useState(NO_CHANGE);
  const [minimumAvailability, setMinimumAvailability] = useState(NO_CHANGE);
  const [rootFolderId, setRootFolderId] = useState(NO_CHANGE);
  const [qualityProfileId, setQualityProfileId] = useState(NO_CHANGE);

  const boolOptions = useMemo<SelectInputOption[]>(
    () => [
      { key: NO_CHANGE, value: translate('NoChange') },
      { key: 'true', value: translate('Enabled') },
      { key: 'false', value: translate('Disabled') },
    ],
    []
  );

  const availabilityOptions = useMemo(
    () => getMovieAvailabilityOptions(true),
    []
  );

  const rootOptions = useMemo<SelectInputOption[]>(
    () => [
      { key: NO_CHANGE, value: translate('NoChange') },
      ...rootFolders.map((root) => ({
        key: String(root.id),
        value: root.path,
      })),
    ],
    [rootFolders]
  );

  const profileOptions = useMemo<SelectInputOption[]>(
    () => [
      { key: NO_CHANGE, value: translate('NoChange') },
      ...qualityProfiles.map((profile) => ({
        key: String(profile.id),
        value: profile.name,
      })),
    ],
    [qualityProfiles]
  );

  const makeChange =
    (setter: React.Dispatch<React.SetStateAction<string>>) =>
    ({ value }: InputChanged<string>) => {
      setter(value);
    };

  const handleSave = useCallback(() => {
    const payload: Record<string, unknown> = {};

    if (enabled !== NO_CHANGE) {
      payload.enabled = enabled === 'true';
    }

    if (automaticAdd !== NO_CHANGE) {
      payload.enableAutomaticAdd = automaticAdd === 'true';
    }

    if (searchOnAdd !== NO_CHANGE) {
      payload.searchOnAdd = searchOnAdd === 'true';
    }

    if (monitored !== NO_CHANGE) {
      payload.monitored = monitored === 'true';
    }

    if (minimumAvailability !== NO_CHANGE) {
      payload.minimumAvailability = minimumAvailability as MovieAvailability;
    }

    if (rootFolderId !== NO_CHANGE) {
      payload.rootFolderId = Number(rootFolderId);
    }

    if (qualityProfileId !== NO_CHANGE) {
      payload.qualityProfileId = Number(qualityProfileId);
    }

    onSave(payload);
  }, [
    automaticAdd,
    enabled,
    minimumAvailability,
    monitored,
    onSave,
    qualityProfileId,
    rootFolderId,
    searchOnAdd,
  ]);

  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>{translate('EditSelectedImportLists')}</ModalHeader>
        <ModalBody>
          <FormGroup>
            <FormLabel>{translate('Enabled')}</FormLabel>
            <SelectInput<string>
              name="enabled"
              value={enabled}
              values={boolOptions}
              onChange={makeChange(setEnabled)}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('AutoAdd')}</FormLabel>
            <SelectInput<string>
              name="automaticAdd"
              value={automaticAdd}
              values={boolOptions}
              onChange={makeChange(setAutomaticAdd)}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('MovieImportListSearchOnAdd')}</FormLabel>
            <SelectInput<string>
              name="searchOnAdd"
              value={searchOnAdd}
              values={boolOptions}
              onChange={makeChange(setSearchOnAdd)}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('Monitored')}</FormLabel>
            <SelectInput<string>
              name="monitored"
              value={monitored}
              values={boolOptions}
              onChange={makeChange(setMonitored)}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('MinimumAvailability')}</FormLabel>
            <SelectInput<string>
              name="minimumAvailability"
              value={minimumAvailability}
              values={availabilityOptions}
              onChange={makeChange(setMinimumAvailability)}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('RootFolder')}</FormLabel>
            <SelectInput<string>
              name="rootFolderId"
              value={rootFolderId}
              values={rootOptions}
              onChange={makeChange(setRootFolderId)}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('QualityProfile')}</FormLabel>
            <SelectInput<string>
              name="qualityProfileId"
              value={qualityProfileId}
              values={profileOptions}
              onChange={makeChange(setQualityProfileId)}
            />
          </FormGroup>
        </ModalBody>

        <ModalFooter>
          <Button onPress={onModalClose}>{translate('Cancel')}</Button>
          <Button kind={kinds.PRIMARY} onPress={handleSave}>
            {translate('Apply')}
          </Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default ManageMovieImportListsEditModal;
