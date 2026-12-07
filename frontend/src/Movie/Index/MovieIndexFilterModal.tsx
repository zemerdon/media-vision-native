import React, { useCallback } from 'react';
import FilterModal, { FilterModalProps } from 'Components/Filter/FilterModal';
import Movie from 'Movie/Movie';
import { setMovieOption } from 'Movie/movieOptionsStore';
import { MOVIE_FILTER_BUILDER } from 'Movie/useMovieIndex';
import { useMovies } from 'Movie/useMovies';

type MovieIndexFilterModalProps = FilterModalProps<Movie>;

export default function MovieIndexFilterModal(
  props: MovieIndexFilterModalProps
) {
  const { data: sectionItems } = useMovies();

  const dispatchSetFilter = useCallback(
    ({ selectedFilterKey }: { selectedFilterKey: string | number }) => {
      setMovieOption('selectedFilterKey', selectedFilterKey);
    },
    []
  );

  return (
    <FilterModal
      {...props}
      sectionItems={sectionItems}
      filterBuilderProps={MOVIE_FILTER_BUILDER}
      customFilterType="movie"
      dispatchSetFilter={dispatchSetFilter}
    />
  );
}
