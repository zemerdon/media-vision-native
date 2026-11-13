import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import Alert from 'Components/Alert';
import Form from 'Components/Form/Form';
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
import { MovieDiscoverItem, useAddDiscoveredMovie } from './useMovieDiscover';

interface Props {
  item: MovieDiscoverItem;
  isOpen: boolean;
  onModalClose: () => void;
}

function AddDiscoveredMovieModalInner({ item, isOpen, onModalClose }: Props) {
  const navigate = useNavigate();
  const { data: roots } = useMovieRootFolders();
  const { data: profiles } = useMovieQualityProfiles();
  const [rootFolderId, setRootFolderId] = useState(0);
  const [qualityProfileId, setQualityProfileId] = useState(0);
  const [monitored, setMonitored] = useState(true);
  const [searchOnAdd, setSearchOnAdd] = useState(false);
  const [minimumAvailability, setMinimumAvailability] =
    useState<MovieAvailability>('released');
  const [tags, setTags] = useState<number[]>([]);

  const { addDiscoveredMovie, isAdding, addError } = useAddDiscoveredMovie(
    (movie) => {
      onModalClose();
      navigate(`/movies/${movie.id}`);
    }
  );

  useEffect(() => {
    if (!isOpen) {
      return;
    }

    if (!rootFolderId && roots.length) {
      setRootFolderId(roots[0].id);
    }

    if (!qualityProfileId && profiles.length) {
      const preferred =
        profiles.find((profile) => profile.name === 'Any') ?? profiles[0];
      setQualityProfileId(preferred.id);
    }
  }, [isOpen, profiles, qualityProfileId, rootFolderId, roots]);

  const rootOptions = useMemo<SelectInputOption[]>(
    () =>
      roots.map((root) => ({
        key: root.id,
        value: root.path,
      })),
    [roots]
  );

  const profileOptions = useMemo<SelectInputOption[]>(
    () =>
      profiles.map((profile) => ({
        key: profile.id,
        value: profile.name,
      })),
    [profiles]
  );

  const availabilityOptions = useMemo(() => getMovieAvailabilityOptions(), []);

  const handleAdd = useCallback(() => {
    if (!rootFolderId || !qualityProfileId) {
      return;
    }

    addDiscoveredMovie({
      imdbId: item.imdbId,
      tmdbId: item.tmdbId,
      title: item.title,
      year: item.year,
      monitored,
      minimumAvailability,
      qualityProfileId,
      rootFolderId,
      searchOnAdd,
      tags,
    });
  }, [
    addDiscoveredMovie,
    item,
    minimumAvailability,
    monitored,
    qualityProfileId,
    rootFolderId,
    searchOnAdd,
    tags,
  ]);

  const handleRootChange = useCallback(({ value }: InputChanged<string>) => {
    setRootFolderId(Number(value));
  }, []);

  const handleProfileChange = useCallback(({ value }: InputChanged<string>) => {
    setQualityProfileId(Number(value));
  }, []);

  const handleMonitoredChange = useCallback(
    ({ value }: InputChanged<boolean>) => {
      setMonitored(value);
    },
    []
  );

  const handleSearchOnAddChange = useCallback(
    ({ value }: InputChanged<boolean>) => {
      setSearchOnAdd(value);
    },
    []
  );

  const handleAvailabilityChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setMinimumAvailability(value as MovieAvailability);
    },
    []
  );

  const handleTagsChange = useCallback(({ value }: InputChanged<number[]>) => {
    setTags(value);
  }, []);

  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>
          {item.title}
          {item.year ? ` (${item.year})` : ''}
        </ModalHeader>

        <ModalBody>
          {addError ? (
            <Alert kind={kinds.DANGER}>
              {translate('MovieDiscoverAddError')}
            </Alert>
          ) : null}

          {item.needsImdbResolution ? (
            <Alert kind={kinds.INFO}>
              {translate('MovieDiscoverWillResolveImdb')}
            </Alert>
          ) : null}

          <Form>
            <FormGroup>
              <FormLabel>{translate('RootFolder')}</FormLabel>
              <SelectInput<string>
                name="rootFolderId"
                value={rootFolderId}
                values={rootOptions}
                onChange={handleRootChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('QualityProfile')}</FormLabel>
              <SelectInput<string>
                name="qualityProfileId"
                value={qualityProfileId}
                values={profileOptions}
                onChange={handleProfileChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('MinimumAvailability')}</FormLabel>
              <SelectInput<string>
                name="minimumAvailability"
                value={minimumAvailability}
                values={availabilityOptions}
                onChange={handleAvailabilityChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('Monitored')}</FormLabel>
              <FormInputGroup
                type={inputTypes.CHECK}
                name="monitored"
                value={monitored}
                onChange={handleMonitoredChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('SearchOnAdd')}</FormLabel>
              <FormInputGroup
                type={inputTypes.CHECK}
                name="searchOnAdd"
                value={searchOnAdd}
                onChange={handleSearchOnAddChange}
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
          </Form>
        </ModalBody>

        <ModalFooter>
          <Button onPress={onModalClose}>{translate('Cancel')}</Button>
          <SpinnerButton
            kind={kinds.SUCCESS}
            isDisabled={!rootFolderId || !qualityProfileId}
            isSpinning={isAdding}
            onPress={handleAdd}
          >
            {translate('AddMovie')}
          </SpinnerButton>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

function AddDiscoveredMovieModal(props: Props) {
  return (
    <MovieTagApiProvider>
      <AddDiscoveredMovieModalInner {...props} />
    </MovieTagApiProvider>
  );
}

export default AddDiscoveredMovieModal;
