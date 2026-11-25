import { keepPreviousData } from '@tanstack/react-query';
import { useEffect, useMemo } from 'react';
import Episode from 'Episode/Episode';
import { setEpisodeQueryKey } from 'Episode/useEpisode';
import { Filter, FilterBuilderProp } from 'Filters/Filter';
import { useCustomFiltersList } from 'Filters/useCustomFilters';
import usePage from 'Helpers/Hooks/usePage';
import usePagedApiQuery from 'Helpers/Hooks/usePagedApiQuery';
import { filterBuilderValueTypes } from 'Helpers/Props';
import findSelectedFilters from 'Utilities/Filter/findSelectedFilters';
import translate from 'Utilities/String/translate';
import { useMissingOptions } from './missingOptionsStore';

const missingFilter = (
  key: string,
  label: () => string,
  monitored: boolean,
  includeSpecials: boolean
): Filter => ({
  key,
  label,
  filters: [
    { key: 'monitored', value: [monitored], type: 'equal' },
    { key: 'includeSpecials', value: [includeSpecials], type: 'equal' },
  ],
});

export const FILTERS: Filter[] = [
  missingFilter('monitored', () => translate('Monitored'), true, false),
  missingFilter('unmonitored', () => translate('Unmonitored'), false, false),
  missingFilter(
    'monitoredWithSpecials',
    () => translate('MonitoredWithSpecials'),
    true,
    true
  ),
  missingFilter(
    'unmonitoredWithSpecials',
    () => translate('UnmonitoredWithSpecials'),
    false,
    true
  ),
  // Retain the former persisted filter key.
  missingFilter(
    'excludeSpecials',
    () => translate('ExcludeSpecials'),
    true,
    false
  ),
];

export const FILTER_BUILDER: FilterBuilderProp<Episode>[] = [
  {
    name: 'monitored',
    label: () => translate('Monitored'),
    type: 'equal',
    valueType: filterBuilderValueTypes.BOOL,
  },
  {
    name: 'includeSpecials',
    label: () => translate('IncludeSpecials'),
    type: 'equal',
    valueType: filterBuilderValueTypes.BOOL,
  },
  {
    name: 'seriesIds',
    label: () => translate('Series'),
    type: 'equal',
    valueType: filterBuilderValueTypes.SERIES,
  },
  {
    name: 'qualityProfileIds',
    label: () => translate('QualityProfile'),
    type: 'equal',
    valueType: filterBuilderValueTypes.QUALITY_PROFILE,
  },
  {
    name: 'seriesType',
    label: () => translate('SeriesType'),
    type: 'equal',
    valueType: filterBuilderValueTypes.SERIES_TYPES,
  },
  {
    name: 'seriesTags',
    label: () => translate('Tags'),
    type: 'array',
    valueType: filterBuilderValueTypes.TAG,
  },
];

const useMissing = () => {
  const { page, goToPage } = usePage('missing');
  const { pageSize, selectedFilterKey, sortKey, sortDirection } =
    useMissingOptions();
  const customFilters = useCustomFiltersList('wanted.missing');

  const filters = useMemo(() => {
    const selected = findSelectedFilters(
      selectedFilterKey,
      FILTERS,
      customFilters
    );
    return [
      ...selected,
      ...FILTERS[0].filters.filter(
        (f) => !selected.some((s) => s.key === f.key)
      ),
    ];
  }, [selectedFilterKey, customFilters]);

  const { isPlaceholderData, queryKey, ...query } = usePagedApiQuery<Episode>({
    path: '/wanted/missing',
    page,
    pageSize,
    filters,
    sortKey,
    sortDirection,
    queryOptions: {
      placeholderData: keepPreviousData,
    },
  });

  useEffect(() => {
    if (!isPlaceholderData) {
      setEpisodeQueryKey('wanted.missing', queryKey);
    }
  }, [isPlaceholderData, queryKey]);

  return {
    ...query,
    goToPage,
    isPlaceholderData,
    page,
    filters,
  };
};

export default useMissing;

export const useFilters = () => {
  return FILTERS;
};
