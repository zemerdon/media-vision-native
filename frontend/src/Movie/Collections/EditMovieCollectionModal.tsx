import React, { useCallback, useEffect, useMemo, useState } from 'react';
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
import {
  MovieCollectionMember,
  MovieCollectionModel,
  useAddMissingCollectionMovies,
  useAddMovieCollectionMember,
  useRefreshMovieCollection,
  useUpdateMovieCollection,
} from './useMovieCollections';

interface MemberProps {
  collectionId: number;
  member: MovieCollectionMember;
}

function CollectionMember({ collectionId, member }: MemberProps) {
  const { addMember, isAdding } = useAddMovieCollectionMember(
    collectionId,
    member.id
  );

  const handleAdd = useCallback(() => {
    addMember();
  }, [addMember]);

  return (
    <div
      style={{
        alignItems: 'center',
        display: 'flex',
        gap: '12px',
        justifyContent: 'space-between',
        padding: '8px 0',
      }}
    >
      <div>
        <strong>{member.title}</strong>
        {member.year ? ` (${member.year})` : ''}
        <div>
          {member.imdbId ?? translate('MovieCollectionNeedsImdbResolution')}
        </div>
      </div>

      <div style={{ display: 'flex', gap: '8px' }}>
        {member.isExisting && member.existingMovieId ? (
          <Button to={`/movies/${member.existingMovieId}`}>
            {translate('View')}
          </Button>
        ) : null}

        {!member.isExisting && member.isExcluded ? (
          <Button isDisabled={true}>{translate('Excluded')}</Button>
        ) : null}

        {member.canAdd ? (
          <SpinnerButton
            kind={kinds.SUCCESS}
            isSpinning={isAdding}
            onPress={handleAdd}
          >
            {translate('AddMovie')}
          </SpinnerButton>
        ) : null}
      </div>
    </div>
  );
}

interface Props {
  collection: MovieCollectionModel;
  isOpen: boolean;
  onModalClose: () => void;
}

function EditMovieCollectionModalInner({
  collection,
  isOpen,
  onModalClose,
}: Props) {
  const { data: rootFolders } = useMovieRootFolders();
  const { data: qualityProfiles } = useMovieQualityProfiles();
  const [monitored, setMonitored] = useState(collection.monitored);
  const [searchOnAdd, setSearchOnAdd] = useState(collection.searchOnAdd);
  const [minimumAvailability, setMinimumAvailability] =
    useState<MovieAvailability>(collection.minimumAvailability);
  const [rootFolderId, setRootFolderId] = useState(collection.rootFolderId);
  const [qualityProfileId, setQualityProfileId] = useState(
    collection.qualityProfileId
  );
  const [tags, setTags] = useState<number[]>(collection.tags ?? []);

  const { updateCollection, isUpdating, updateError } =
    useUpdateMovieCollection(collection.id);
  const { refreshCollection, isRefreshing, refreshError } = useRefreshMovieCollection(
    collection.id
  );
  const { addMissingMovies, isAddingMissing } = useAddMissingCollectionMovies(
    collection.id
  );
  useEffect(() => {
    if (!isOpen) {
      return;
    }

    setMonitored(collection.monitored);
    setSearchOnAdd(collection.searchOnAdd);
    setMinimumAvailability(collection.minimumAvailability);
    setRootFolderId(collection.rootFolderId);
    setQualityProfileId(collection.qualityProfileId);
    setTags(collection.tags ?? []);
  }, [collection, isOpen]);

  const rootOptions = useMemo<SelectInputOption[]>(
    () =>
      rootFolders.map((root) => ({
        key: root.id,
        value: root.path,
      })),
    [rootFolders]
  );

  const profileOptions = useMemo<SelectInputOption[]>(
    () =>
      qualityProfiles.map((profile) => ({
        key: profile.id,
        value: profile.name,
      })),
    [qualityProfiles]
  );

  const availabilityOptions = useMemo(() => getMovieAvailabilityOptions(), []);

  const handleSave = useCallback(() => {
    updateCollection({
      ...collection,
      monitored,
      searchOnAdd,
      minimumAvailability,
      rootFolderId,
      qualityProfileId,
      tags,
    });
  }, [
    collection,
    minimumAvailability,
    monitored,
    qualityProfileId,
    rootFolderId,
    searchOnAdd,
    tags,
    updateCollection,
  ]);

  const handleRefresh = useCallback(() => {
    refreshCollection();
  }, [refreshCollection]);

  const handleAddMissing = useCallback(() => {
    addMissingMovies();
  }, [addMissingMovies]);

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

  const handleRootChange = useCallback(({ value }: InputChanged<string>) => {
    setRootFolderId(Number(value));
  }, []);

  const handleProfileChange = useCallback(({ value }: InputChanged<string>) => {
    setQualityProfileId(Number(value));
  }, []);

  const handleTagsChange = useCallback(({ value }: InputChanged<number[]>) => {
    setTags(value);
  }, []);

  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>{collection.title}</ModalHeader>

        <ModalBody>
          {refreshError ? (
        <Alert kind={kinds.DANGER}>
          Movie collection refresh failed. See application logs.
        </Alert>
      ) : null}
      {updateError ? (
            <Alert kind={kinds.DANGER}>
              {translate('MovieCollectionSaveError')}
            </Alert>
          ) : null}

          {collection.overview ? <p>{collection.overview}</p> : null}

          <Form>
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
              <FormLabel>{translate('MinimumAvailability')}</FormLabel>
              <SelectInput<string>
                name="minimumAvailability"
                value={minimumAvailability}
                values={availabilityOptions}
                onChange={handleAvailabilityChange}
              />
            </FormGroup>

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
              <FormLabel>{translate('Tags')}</FormLabel>
              <FormInputGroup
                type={inputTypes.TAG}
                name="tags"
                value={tags}
                onChange={handleTagsChange}
              />
            </FormGroup>
          </Form>

          <h3>{translate('Movies')}</h3>

          {collection.movies.length ? (
            collection.movies.map((member) => (
              <CollectionMember
                key={member.id}
                collectionId={collection.id}
                member={member}
              />
            ))
          ) : (
            <Alert kind={kinds.INFO}>
              {translate('MovieCollectionNoMembers')}
            </Alert>
          )}
        </ModalBody>

        <ModalFooter>
          <Button onPress={onModalClose}>{translate('Cancel')}</Button>

          <SpinnerButton isSpinning={isRefreshing} onPress={handleRefresh}>
            {translate('Refresh')}
          </SpinnerButton>

          <SpinnerButton
            kind={kinds.PRIMARY}
            isDisabled={!collection.missingMovies}
            isSpinning={isAddingMissing}
            onPress={handleAddMissing}
          >
            {translate('AddMissing')}
          </SpinnerButton>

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

function EditMovieCollectionModal(props: Props) {
  return (
    <MovieTagApiProvider>
      <EditMovieCollectionModalInner {...props} />
    </MovieTagApiProvider>
  );
}

export default EditMovieCollectionModal;
