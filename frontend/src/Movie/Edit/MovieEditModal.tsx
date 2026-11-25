import React, { useCallback, useEffect, useState } from 'react';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import Button from 'Components/Link/Button';
import SpinnerErrorButton from 'Components/Link/SpinnerErrorButton';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { inputTypes, sizes } from 'Helpers/Props';
import { getMovieAvailabilityOptions } from 'Movie/Availability/MovieAvailability';
import Movie, { MovieAvailability } from 'Movie/Movie';
import { useMovieQualityProfiles } from 'Movie/Quality/useMovieQualityProfiles';
import MovieTagApiProvider from 'Movie/Tags/MovieTagApiProvider';
import { useBulkEditMovies } from 'Movie/useMovies';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';

interface Props {
  isOpen: boolean;
  movie: Movie;
  onModalClose: () => void;
}

function MovieEditModalContent({ movie, onModalClose }: Omit<Props, 'isOpen'>) {
  const { data: profiles } = useMovieQualityProfiles();
  const [monitored, setMonitored] = useState(movie.monitored);
  const [qualityProfileId, setQualityProfileId] = useState(
    movie.qualityProfileId
  );
  const [minimumAvailability, setMinimumAvailability] =
    useState<MovieAvailability>(movie.minimumAvailability ?? 'released');
  const [tags, setTags] = useState<number[]>(movie.tags ?? []);

  useEffect(() => {
    setMonitored(movie.monitored);
    setQualityProfileId(movie.qualityProfileId);
    setMinimumAvailability(movie.minimumAvailability ?? 'released');
    setTags(movie.tags ?? []);
  }, [movie]);

  const { editMovies, isEditingMovies, editMoviesError } =
    useBulkEditMovies(onModalClose);

  const availabilityOptions = getMovieAvailabilityOptions();

  const profileOptions: SelectInputOption[] = profiles.map((profile) => ({
    key: profile.id,
    value: profile.name,
  }));

  const onMonitoredChange = useCallback(({ value }: InputChanged<boolean>) => {
    setMonitored(value);
  }, []);

  const onProfileChange = useCallback(({ value }: InputChanged<string>) => {
    setQualityProfileId(Number(value));
  }, []);

  const onMinimumAvailabilityChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setMinimumAvailability(value as MovieAvailability);
    },
    []
  );

  const onTagsChange = useCallback(({ value }: InputChanged<number[]>) => {
    setTags(value);
  }, []);

  const onSave = useCallback(() => {
    editMovies({
      movieIds: [movie.id],
      monitored,
      minimumAvailability,
      qualityProfileId,
      tags,
      applyTags: 'replace',
    });
  }, [
    editMovies,
    minimumAvailability,
    monitored,
    movie.id,
    qualityProfileId,
    tags,
  ]);

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>
        {translate('Edit')} - {movie.title}
      </ModalHeader>
      <ModalBody>
        <FormGroup>
          <FormLabel>{translate('Monitored')}</FormLabel>
          <FormInputGroup
            type={inputTypes.CHECK}
            name="monitored"
            value={monitored}
            onChange={onMonitoredChange}
          />
        </FormGroup>

        <FormGroup>
          <FormLabel>{translate('MinimumAvailability')}</FormLabel>
          <SelectInput<string>
            name="minimumAvailability"
            value={minimumAvailability}
            values={availabilityOptions}
            onChange={onMinimumAvailabilityChange}
          />
        </FormGroup>

        <FormGroup>
          <FormLabel>{translate('QualityProfile')}</FormLabel>
          <SelectInput<string>
            name="qualityProfileId"
            value={qualityProfileId}
            values={profileOptions}
            onChange={onProfileChange}
          />
        </FormGroup>

        <FormGroup>
          <FormLabel>{translate('Tags')}</FormLabel>
          <FormInputGroup
            type={inputTypes.TAG}
            name="tags"
            value={tags}
            onChange={onTagsChange}
          />
        </FormGroup>
      </ModalBody>

      <ModalFooter>
        <Button onPress={onModalClose}>{translate('Cancel')}</Button>
        <SpinnerErrorButton
          isSpinning={isEditingMovies}
          error={editMoviesError}
          onPress={onSave}
        >
          {translate('Save')}
        </SpinnerErrorButton>
      </ModalFooter>
    </ModalContent>
  );
}

function MovieEditModal({ isOpen, movie, onModalClose }: Props) {
  return (
    <Modal isOpen={isOpen} size={sizes.MEDIUM} onModalClose={onModalClose}>
      <MovieTagApiProvider>
        <MovieEditModalContent movie={movie} onModalClose={onModalClose} />
      </MovieTagApiProvider>
    </Modal>
  );
}

export default MovieEditModal;
