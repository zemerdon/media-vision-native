import { useMemo } from 'react';
import Series from 'Series/Series';
import useSeries from 'Series/useSeries';

export type SeriesIdentity = Pick<
  Series,
  'metadataSource' | 'imdbId' | 'tvdbId' | 'tmdbId'
>;

export function getSeriesIdentityKey(series: SeriesIdentity) {
  if (series.metadataSource === 'imdb' && series.imdbId) {
    return `imdb:${series.imdbId.toLowerCase()}`;
  }

  if (series.metadataSource === 'tvdb' && series.tvdbId > 0) {
    return `tvdb:${series.tvdbId}`;
  }

  if (series.metadataSource === 'tmdb' && series.tmdbId > 0) {
    return `tmdb:${series.tmdbId}`;
  }

  if (series.imdbId) {
    return `imdb:${series.imdbId.toLowerCase()}`;
  }

  if (series.tvdbId > 0) {
    return `tvdb:${series.tvdbId}`;
  }

  if (series.tmdbId > 0) {
    return `tmdb:${series.tmdbId}`;
  }

  return undefined;
}

function useExistingSeries(candidate: SeriesIdentity | undefined) {
  const { data: series = [] } = useSeries();

  return useMemo(() => {
    if (!candidate) {
      return false;
    }

    const key = getSeriesIdentityKey(candidate);

    if (!key) {
      return false;
    }

    return series.some((item) => getSeriesIdentityKey(item) === key);
  }, [candidate, series]);
}

export default useExistingSeries;
