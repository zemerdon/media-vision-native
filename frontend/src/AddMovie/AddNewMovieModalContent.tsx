import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import styles from 'AddSeries/AddNewSeries/AddNewSeriesModalContent.css';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import SpinnerButton from 'Components/Link/SpinnerButton';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { inputTypes, kinds } from 'Helpers/Props';
import { getMovieAvailabilityOptions } from 'Movie/Availability/MovieAvailability';
import Movie, { MovieAvailability } from 'Movie/Movie';
import MoviePoster from 'Movie/MoviePoster';
import { useMovieQualityProfiles } from 'Movie/Quality/useMovieQualityProfiles';
import { useMovieRootFolders } from 'Movie/RootFolder/useMovieRootFolders';
import MovieTagApiProvider from 'Movie/Tags/MovieTagApiProvider';
import { useAddMovie } from 'Movie/useMovies';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';

interface Props {
  movie: Movie;
  onModalClose: () => void;
}

function AddNewMovieModalContentInner({ movie, onModalClose }: Props) {
  const navigate = useNavigate();
  const { data: rootFolders } = useMovieRootFolders();
  const { data: qualityProfiles } = useMovieQualityProfiles();
  const [rootFolderId, setRootFolderId] = useState<number>(0);
  const [qualityProfileId, setQualityProfileId] = useState<number>(0);
  const [monitored, setMonitored] = useState(true);
  const [minimumAvailability, setMinimumAvailability] =
    useState<MovieAvailability>('released');
  const [tags, setTags] = useState<number[]>([]);

  const { addMovie, isAdding } = useAddMovie((added) => {
    onModalClose();
    navigate(`/movies/${added.id}`);
  });

  useEffect(() => {
    if (!rootFolderId && rootFolders.length) {
      setRootFolderId(rootFolders[0].id);
    }
  }, [rootFolderId, rootFolders]);

  useEffect(() => {
    if (!qualityProfileId && qualityProfiles.length) {
      const preferred =
        qualityProfiles.find((profile) => profile.name === 'Any') ??
        qualityProfiles[0];
      setQualityProfileId(preferred.id);
    }
  }, [qualityProfileId, qualityProfiles]);

  const rootFolderOptions = useMemo<SelectInputOption[]>(
    () =>
      rootFolders.map((root) => ({
        key: root.id,
        value: root.path,
      })),
    [rootFolders]
  );

  const availabilityOptions = useMemo(() => getMovieAvailabilityOptions(), []);

  const profileOptions = useMemo<SelectInputOption[]>(
    () =>
      qualityProfiles.map((profile) => ({
        key: profile.id,
        value: profile.name,
      })),
    [qualityProfiles]
  );

  const handleRootFolderChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setRootFolderId(Number(value));
    },
    []
  );

  const handleQualityProfileChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setQualityProfileId(Number(value));
    },
    []
  );

  const handleMonitoredChange = useCallback(
    ({ value }: InputChanged<boolean>) => {
      setMonitored(value);
    },
    []
  );

  const handleMinimumAvailabilityChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setMinimumAvailability(value as MovieAvailability);
    },
    []
  );

  const handleTagsChange = useCallback(({ value }: InputChanged<number[]>) => {
    setTags(value);
  }, []);

  const handleAddPress = useCallback(() => {
    const rootFolder = rootFolders.find((root) => root.id === rootFolderId);

    if (!rootFolder || !qualityProfileId) {
      return;
    }

    addMovie({
      ...movie,
      monitored,
      minimumAvailability,
      path: '',
      rootFolderId,
      rootFolderPath: rootFolder.path,
      qualityProfileId,
      tags,
    });
  }, [
    addMovie,
    minimumAvailability,
    monitored,
    movie,
    qualityProfileId,
    rootFolderId,
    rootFolders,
    tags,
  ]);

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>
        {movie.title}
        {movie.year ? (
          <span className={styles.year}>({movie.year})</span>
        ) : null}
      </ModalHeader>

      <ModalBody>
        <div className={styles.container}>
          <div className={styles.poster}>
            <MoviePoster movie={movie} className={styles.poster} size={250} />
          </div>

          <div className={styles.info}>
            {movie.overview ? (
              <div className={styles.overview}>{movie.overview}</div>
            ) : null}

            <Form>
              <FormGroup>
                <FormLabel>{translate('RootFolder')}</FormLabel>
                <SelectInput<string>
                  name="rootFolderId"
                  value={rootFolderId}
                  values={rootFolderOptions}
                  onChange={handleRootFolderChange}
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
                <FormLabel>{translate('MinimumAvailability')}</FormLabel>
                <SelectInput<string>
                  name="minimumAvailability"
                  value={minimumAvailability}
                  values={availabilityOptions}
                  onChange={handleMinimumAvailabilityChange}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>{translate('QualityProfile')}</FormLabel>
                <SelectInput<string>
                  name="qualityProfileId"
                  value={qualityProfileId}
                  values={profileOptions}
                  onChange={handleQualityProfileChange}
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
          </div>
        </div>
      </ModalBody>

      <ModalFooter className={styles.modalFooter}>
        <SpinnerButton
          className={styles.addButton}
          kind={kinds.SUCCESS}
          isSpinning={isAdding}
          isDisabled={!rootFolderId || !qualityProfileId}
          onPress={handleAddPress}
        >
          {translate('AddNewMovie')}
        </SpinnerButton>
      </ModalFooter>
    </ModalContent>
  );
}

function AddNewMovieModalContent(props: Props) {
  return (
    <MovieTagApiProvider>
      <AddNewMovieModalContentInner {...props} />
    </MovieTagApiProvider>
  );
}

export default AddNewMovieModalContent;
