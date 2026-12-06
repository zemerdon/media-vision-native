import { useMemo } from 'react';
import { FilterBuilderTag } from 'Components/Filter/Builder/FilterBuilderRowValue';
import { Filter, FilterBuilderProp } from 'Filters/Filter';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { useCustomFiltersList } from 'Filters/useCustomFilters';
import {
  filterBuilderTypes,
  filterBuilderValueTypes,
  sortDirections,
} from 'Helpers/Props';
import { FilterType } from 'Helpers/Props/filterTypes';
import getFilterTypePredicate from 'Helpers/Props/getFilterTypePredicate';
import { SortDirection } from 'Helpers/Props/sortDirections';
import Movie from 'Movie/Movie';
import { useMovieOptions } from 'Movie/movieOptionsStore';
import sortByProp from 'Utilities/Array/sortByProp';
import clientSideFilterAndSort from 'Utilities/Filter/clientSideFilterAndSort';
import hasUsablePoster from 'Utilities/Artwork/hasUsablePoster';
import getTitleSortValue from 'Utilities/String/getTitleSortValue';
import translate from 'Utilities/String/translate';
import { useMovies } from './useMovies';

export const MOVIE_FILTERS: Filter[] = [
  {
    key: 'all',
    label: () => translate('All'),
    filters: [],
  },
  {
    key: 'noPosters',
    label: 'No Posters',
    filters: [{ key: 'noPosters', value: [true], type: 'equal' }],
  },
  {
    key: 'monitored',
    label: () => translate('MonitoredOnly'),
    filters: [
      {
        key: 'monitored',
        value: [true],
        type: 'equal',
      },
    ],
  },
  {
    key: 'unmonitored',
    label: () => translate('UnmonitoredOnly'),
    filters: [
      {
        key: 'monitored',
        value: [false],
        type: 'equal',
      },
    ],
  },
  {
    key: 'missing',
    label: () => translate('Missing'),
    filters: [
      {
        key: 'missing',
        value: [true],
        type: 'equal',
      },
    ],
  },
];

const FILTER_PREDICATES = {
  missing: (item: Movie, _filterValue: boolean, _: FilterType) => {
    return item.movieFileCount === 0;
  },
  added: (item: Movie, filterValue: string | Date, type: FilterType) => {
    const predicate = getFilterTypePredicate(type);
    return predicate(item.added, filterValue);
  },
  sizeOnDisk: (item: Movie, filterValue: number, type: FilterType) => {
    const predicate = getFilterTypePredicate(type);
    return predicate(item.sizeOnDisk ?? 0, filterValue);
  },
} as const;

const SORT_PREDICATES = {
  sortTitle: (item: Movie, _: SortDirection) =>
    getTitleSortValue(item.sortTitle || item.title),
  status: (item: Movie, _: SortDirection) => {
    let result = 0;

    if (item.monitored) {
      result += 2;
    }

    if (item.movieFileCount > 0) {
      result++;
    }

    return result;
  },
  sizeOnDisk: (item: Movie, _: SortDirection) => item.sizeOnDisk ?? 0,
  tags: (item: Movie, _: SortDirection) => item.tags?.length ?? 0,
} as const;

export const MOVIE_FILTER_BUILDER: FilterBuilderProp<Movie>[] = [
  {
    name: 'monitored',
    label: () => translate('Monitored'),
    type: filterBuilderTypes.EXACT,
    valueType: filterBuilderValueTypes.BOOL,
  },
  {
    name: 'title',
    label: () => translate('Title'),
    type: filterBuilderTypes.STRING,
  },
  {
    name: 'year',
    label: () => translate('Year'),
    type: filterBuilderTypes.NUMBER,
  },
  {
    name: 'qualityProfileId',
    label: () => translate('QualityProfile'),
    type: filterBuilderTypes.EXACT,
    valueType: filterBuilderValueTypes.QUALITY_PROFILE,
  },
  {
    name: 'added',
    label: () => translate('Added'),
    type: filterBuilderTypes.DATE,
    valueType: filterBuilderValueTypes.DATE,
  },
  {
    name: 'movieFileCount',
    label: () => translate('Files'),
    type: filterBuilderTypes.NUMBER,
  },
  {
    name: 'path',
    label: () => translate('Path'),
    type: filterBuilderTypes.STRING,
  },
  {
    name: 'rootFolderPath',
    label: () => translate('RootFolderPath'),
    type: filterBuilderTypes.EXACT,
  },
  {
    name: 'sizeOnDisk',
    label: () => translate('SizeOnDisk'),
    type: filterBuilderTypes.NUMBER,
    valueType: filterBuilderValueTypes.BYTES,
  },
  {
    name: 'genres',
    label: () => translate('Genres'),
    type: filterBuilderTypes.ARRAY,
    optionsSelector: function (items: ReadonlyArray<Movie>) {
      const genres = items.reduce<FilterBuilderTag<string, string>[]>(
        (acc, movie) => {
          movie.genres.forEach((genre) => {
            acc.push({ id: genre, name: genre });
          });

          return acc;
        },
        []
      );

      return genres.sort(sortByProp('name'));
    },
  },
  {
    name: 'tags',
    label: () => translate('Tags'),
    type: filterBuilderTypes.ARRAY,
    valueType: filterBuilderValueTypes.TAG,
  },
];

export const useMovieIndex = () => {
  const { selectedFilterKey, sortKey, sortDirection } = useMovieOptions();
  const { data: movies, ...queryResult } = useMovies(true);
  const customFilters = useCustomFiltersList('movie');
  const cached = useApiQuery<{ available: boolean; cachedIds: number[] }>({
    path: '/movie/artwork/cached',
    queryOptions: {
      enabled: selectedFilterKey === 'noPosters',
      staleTime: 30_000,
      retry: false,
      refetchOnWindowFocus: false,
    },
  });

  const data = useMemo(() => {
    const cachedIds = new Set(cached.data?.cachedIds ?? []);
    const predicates = {
      ...FILTER_PREDICATES,
      noPosters: (item: Movie, _value: boolean, _type: FilterType) =>
        cached.data?.available === true &&
        !hasUsablePoster(item.id, item.images, cachedIds),
    };
    return clientSideFilterAndSort<
      Movie,
      typeof FILTER_PREDICATES,
      typeof SORT_PREDICATES
    >(movies, {
      selectedFilterKey,
      filters: MOVIE_FILTERS,
      filterPredicates: predicates,
      customFilters,
      sortKey: sortKey as keyof Movie,
      sortDirection,
      secondarySortKey: 'sortTitle',
      secondarySortDirection: sortDirections.ASCENDING,
      sortPredicates: SORT_PREDICATES,
    });
  }, [cached.data, customFilters, movies, selectedFilterKey, sortDirection, sortKey]);

  const needsCache = selectedFilterKey === 'noPosters';
  return {
    ...queryResult,
    isLoading: queryResult.isLoading || (needsCache && cached.isLoading),
    isFetched: queryResult.isFetched && (!needsCache || cached.isFetched),
    isError: queryResult.isError ||
      (needsCache && (cached.isError || cached.data?.available === false)),
    data: data.data,
    totalItems: data.totalItems,
  };
};
