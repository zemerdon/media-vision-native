import React, { useCallback, useMemo, useState } from 'react';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import Button from 'Components/Link/Button';
import SpinnerButton from 'Components/Link/SpinnerButton';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { inputTypes, kinds } from 'Helpers/Props';
import { getMovieAvailabilityOptions } from 'Movie/Availability/MovieAvailability';
import { MovieAvailability } from 'Movie/Movie';
import { useMovieQualityProfiles } from 'Movie/Quality/useMovieQualityProfiles';
import { useMovieRootFolders } from 'Movie/RootFolder/useMovieRootFolders';
import MovieTagApiProvider from 'Movie/Tags/MovieTagApiProvider';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import { useBulkUpdateMovieCollections } from './useMovieCollections';

const NO_CHANGE = 'noChange';

interface Props {
  collectionIds: number[];
  isOpen: boolean;
  onModalClose: () => void;
}

function ManageMovieCollectionsModalInner({
  collectionIds,
  isOpen,
  onModalClose,
}: Props) {
  const { data: roots } = useMovieRootFolders();
  const { data: profiles } = useMovieQualityProfiles();
  const { updateCollections, isUpdating } = useBulkUpdateMovieCollections();
  const [monitored, setMonitored] = useState(NO_CHANGE);
  const [monitorMovies, setMonitorMovies] = useState(NO_CHANGE);
  const [searchOnAdd, setSearchOnAdd] = useState(NO_CHANGE);
  const [minimumAvailability, setMinimumAvailability] = useState(NO_CHANGE);
  const [rootFolderId, setRootFolderId] = useState(NO_CHANGE);
  const [qualityProfileId, setQualityProfileId] = useState(NO_CHANGE);
  const [applyTags, setApplyTags] = useState(NO_CHANGE);
  const [tags, setTags] = useState<number[]>([]);

  const booleanOptions = useMemo<SelectInputOption[]>(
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
      ...roots.map((root) => ({
        key: String(root.id),
        value: root.path,
      })),
    ],
    [roots]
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

  const tagModeOptions = useMemo<SelectInputOption[]>(
    () => [
      { key: NO_CHANGE, value: translate('NoChange') },
      { key: 'add', value: translate('Add') },
      { key: 'remove', value: translate('Remove') },
      { key: 'replace', value: translate('Replace') },
    ],
    []
  );

  const handleSave = useCallback(() => {
    const payload: Parameters<typeof updateCollections>[0] = {
      collectionIds,
    };

    if (monitored !== NO_CHANGE) {
      payload.monitored = monitored === 'true';
    }

    if (monitorMovies !== NO_CHANGE) {
      payload.monitorMovies = monitorMovies === 'true';
    }

    if (searchOnAdd !== NO_CHANGE) {
      payload.searchOnAdd = searchOnAdd === 'true';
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

    if (applyTags !== NO_CHANGE) {
      payload.applyTags = applyTags;
      payload.tags = tags;
    }

    updateCollections(payload, {
      onSuccess: onModalClose,
    });
  }, [
    applyTags,
    collectionIds,
    minimumAvailability,
    monitorMovies,
    monitored,
    onModalClose,
    qualityProfileId,
    rootFolderId,
    searchOnAdd,
    tags,
    updateCollections,
  ]);

  const makeChange =
    (setter: React.Dispatch<React.SetStateAction<string>>) =>
    ({ value }: InputChanged<string>) => {
      setter(value);
    };

  const handleTagsChange = useCallback(({ value }: InputChanged<number[]>) => {
    setTags(value);
  }, []);

  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>{translate('EditSelectedCollections')}</ModalHeader>

        <ModalBody>
          <FormGroup>
            <FormLabel>{translate('Monitored')}</FormLabel>
            <SelectInput<string>
              name="monitored"
              value={monitored}
              values={booleanOptions}
              onChange={makeChange(setMonitored)}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('MonitorMovies')}</FormLabel>
            <SelectInput<string>
              name="monitorMovies"
              value={monitorMovies}
              values={booleanOptions}
              onChange={makeChange(setMonitorMovies)}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('SearchOnAdd')}</FormLabel>
            <SelectInput<string>
              name="searchOnAdd"
              value={searchOnAdd}
              values={booleanOptions}
              onChange={makeChange(setSearchOnAdd)}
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

          <FormGroup>
            <FormLabel>{translate('ApplyTags')}</FormLabel>
            <SelectInput<string>
              name="applyTags"
              value={applyTags}
              values={tagModeOptions}
              onChange={makeChange(setApplyTags)}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('Tags')}</FormLabel>
            <FormInputGroup
              type={inputTypes.TAG}
              name="tags"
              value={tags}
              onChange={handleTagsChange}
            />
          </FormGroup>
        </ModalBody>

        <ModalFooter>
          <Button onPress={onModalClose}>{translate('Cancel')}</Button>
          <SpinnerButton
            kind={kinds.SUCCESS}
            isSpinning={isUpdating}
            onPress={handleSave}
          >
            {translate('Save')}
          </SpinnerButton>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

function ManageMovieCollectionsModal(props: Props) {
  return (
    <MovieTagApiProvider>
      <ManageMovieCollectionsModalInner {...props} />
    </MovieTagApiProvider>
  );
}

export default ManageMovieCollectionsModal;
