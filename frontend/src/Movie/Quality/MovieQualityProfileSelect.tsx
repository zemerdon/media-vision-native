import { useMutation, useQueryClient } from '@tanstack/react-query';
import React, { useCallback, useMemo } from 'react';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import { addOrUpdateQueryClientItem } from 'Helpers/Hooks/useApiMutation';
import Movie from 'Movie/Movie';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import { QualityProfileModel } from 'Settings/Profiles/Quality/useQualityProfiles';
import { InputChanged } from 'typings/inputs';
import fetchJson, { ApiError } from 'Utilities/Fetch/fetchJson';
import getQueryPath from 'Utilities/Fetch/getQueryPath';

interface MovieQualityProfileSelectProps {
  movie: Movie;
  profiles: readonly QualityProfileModel[];
}

function MovieQualityProfileSelect({
  movie,
  profiles,
}: MovieQualityProfileSelectProps) {
  const queryClient = useQueryClient();
  const values = useMemo<SelectInputOption[]>(
    () =>
      profiles.map((profile) => ({
        key: profile.id,
        value: profile.name,
      })),
    [profiles]
  );

  const { mutate, isPending } = useMutation<Movie, ApiError, number>({
    mutationFn: (qualityProfileId) =>
      fetchJson<Movie, void>({
        path: getQueryPath(
          `/movie/${movie.id}/qualityprofile/${qualityProfileId}`,
          MOVIE_API_ROOT
        ),
        method: 'POST',
        headers: {
          'X-Api-Key': window.MediaVision.apiKey,
          'X-MediaVision-Client': 'MediaVision',
        },
      }),
    onSuccess: (updated) => {
      queryClient.setQueryData<Movie[]>(
        movieApiQueryKey('/movie'),
        (oldMovies = []) => addOrUpdateQueryClientItem(oldMovies, updated, 'id')
      );
    },
  });

  const handleChange = useCallback(
    ({ value }: InputChanged<string>) => {
      mutate(Number(value));
    },
    [mutate]
  );

  return (
    <SelectInput<string>
      name={`movieQualityProfile-${movie.id}`}
      value={movie.qualityProfileId}
      values={values}
      isDisabled={isPending || profiles.length === 0}
      onChange={handleChange}
    />
  );
}

export default MovieQualityProfileSelect;
