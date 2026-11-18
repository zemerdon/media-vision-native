import { createOptionsStore } from 'Helpers/Hooks/useOptionsStore';
import { SortDirection } from 'Helpers/Props/sortDirections';

export interface MovieImportListExclusionOptions {
  pageSize: number;
  sortKey: string;
  sortDirection: SortDirection;
}

const { useOptions, setOption, setSort } =
  createOptionsStore<MovieImportListExclusionOptions>(
    'movie_import_list_exclusion_options',
    () => ({
      pageSize: 20,
      sortKey: 'id',
      sortDirection: 'descending',
    })
  );

export const useMovieImportListExclusionOptions = useOptions;
export const setMovieImportListExclusionOption = setOption;
export const setMovieImportListExclusionSort = setSort;
