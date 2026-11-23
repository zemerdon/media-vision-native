import Column from 'Components/Table/Column';
import { createOptionsStore } from 'Helpers/Hooks/useOptionsStore';
import translate from 'Utilities/String/translate';

export interface MovieOptions {
  selectedFilterKey: string | number;
  sortKey: string;
  sortDirection: 'ascending' | 'descending';
  view: string;
  columns: Column[];
  posterOptions: {
    detailedProgressBar: boolean;
    size: 'small' | 'medium' | 'large';
    showTitle: boolean;
    showMonitored: boolean;
    showQualityProfile: boolean;
    showTags: boolean;
    showSearchAction: boolean;
  };
  overviewOptions: {
    detailedProgressBar: boolean;
    size: 'small' | 'medium' | 'large';
    showMonitored: boolean;
    showQualityProfile: boolean;
    showYear: boolean;
    showAdded: boolean;
    showFileCount: boolean;
    showPath: boolean;
    showSizeOnDisk: boolean;
    showTags: boolean;
    showSearchAction: boolean;
  };
  tableOptions: {
    showPosters: boolean;
    showSearchAction: boolean;
  };
}

const { useOptions, useOption, setOption, setSort, getOptions } =
  createOptionsStore<MovieOptions>('movie_options', () => {
    return {
      selectedFilterKey: 'all',
      sortKey: 'sortTitle',
      sortDirection: 'ascending',
      view: 'posters',
      posterOptions: {
        detailedProgressBar: false,
        size: 'large',
        showTitle: false,
        showMonitored: true,
        showQualityProfile: true,
        showTags: false,
        showSearchAction: false,
      },
      overviewOptions: {
        detailedProgressBar: false,
        size: 'medium',
        showMonitored: true,
        showQualityProfile: true,
        showYear: true,
        showAdded: false,
        showFileCount: true,
        showPath: false,
        showSizeOnDisk: false,
        showTags: false,
        showSearchAction: false,
      },
      tableOptions: {
        showPosters: false,
        showSearchAction: false,
      },
      columns: [
        {
          name: 'status',
          label: '',
          columnLabel: () => translate('Status'),
          isSortable: true,
          isVisible: true,
          isModifiable: 'disabled',
        },
        {
          name: 'sortTitle',
          label: () => translate('Title'),
          isSortable: true,
          isVisible: true,
          isModifiable: 'disabled',
        },
        {
          name: 'year',
          label: () => translate('Year'),
          isSortable: true,
          isVisible: true,
        },
        {
          name: 'qualityProfileId',
          label: () => translate('QualityProfile'),
          isSortable: true,
          isVisible: true,
        },
        {
          name: 'added',
          label: () => translate('Added'),
          isSortable: true,
          isVisible: false,
        },
        {
          name: 'movieFileCount',
          label: () => translate('Files'),
          isSortable: true,
          isVisible: true,
        },
        {
          name: 'path',
          label: () => translate('Path'),
          isSortable: true,
          isVisible: false,
        },
        {
          name: 'sizeOnDisk',
          label: () => translate('SizeOnDisk'),
          isSortable: true,
          isVisible: false,
        },
        {
          name: 'genres',
          label: () => translate('Genres'),
          isSortable: false,
          isVisible: false,
        },
        {
          name: 'tags',
          label: () => translate('Tags'),
          isSortable: true,
          isVisible: false,
        },
        {
          name: 'actions',
          label: '',
          columnLabel: () => translate('Actions'),
          isVisible: true,
          isModifiable: 'disabled',
        },
      ],
    };
  });

export const useMovieOptions = useOptions;
export const useMovieOption = useOption;
export const setMovieOption = setOption;
export const setMovieSort = setSort;

export const useMoviePosterOptions = () => useOption('posterOptions');

export const setMoviePosterOptions = (
  options: Partial<MovieOptions['posterOptions']>
) => {
  const currentOptions = getOptions().posterOptions;
  setMovieOption('posterOptions', { ...currentOptions, ...options });
};

export const useMovieOverviewOptions = () => useOption('overviewOptions');

export const setMovieOverviewOptions = (
  options: Partial<MovieOptions['overviewOptions']>
) => {
  const currentOptions = getOptions().overviewOptions;
  setMovieOption('overviewOptions', { ...currentOptions, ...options });
};

export const useMovieTableOptions = () => useOption('tableOptions');

export const setMovieTableOptions = (
  options: Partial<MovieOptions['tableOptions']>
) => {
  const currentOptions = getOptions().tableOptions;
  setMovieOption('tableOptions', { ...currentOptions, ...options });
};
