import { useMemo } from 'react';
import Series from 'Series/Series';
import useSeries from 'Series/useSeries';

export type SeriesIdentity = Pick<
  Series,
  'metadataSource' | 'imdbId' | 'tvdbId' | 'tmdbId' | 'lookupLinkedTvdbId'
>;

export function getSeriesIdentityKey(series: SeriesIdentity) {
  if (series.metadataSource === 'imdb' && series.imdbId) {
    return `imdb:${series.imdbId!.toLowerCase()}`;
  }

  if (series.metadataSource === 'tvdb' && series.tvdbId > 0) {
    return `tvdb:${series.tvdbId}`;
  }

  if (series.metadataSource === 'tmdb' && series.tmdbId > 0) {
    return `tmdb:${series.tmdbId}`;
  }

  if (series.imdbId) {
    return `imdb:${series.imdbId!.toLowerCase()}`;
  }

  if (series.tvdbId > 0) {
    return `tvdb:${series.tvdbId}`;
  }

  if (series.tmdbId > 0) {
    return `tmdb:${series.tmdbId}`;
  }

  return undefined;
}

export function getSeriesExternalIdentityKeys(
  series: SeriesIdentity
): string[] {
  return [
    ...(/^tt\d{7,}$/i.test(series.imdbId ?? '')
      ? [`imdb:${series.imdbId!.toLowerCase()}`]
      : []),
    ...(series.tvdbId > 0 ? [`tvdb:${series.tvdbId}`] : []),
    ...(series.metadataSource === 'imdb' && (series.lookupLinkedTvdbId ?? 0) > 0
      ? [`tvdb:${series.lookupLinkedTvdbId}`]
      : []),
    ...(series.tmdbId > 0 ? [`tmdb:${series.tmdbId}`] : []),
  ];
}

function useExistingSeries(candidate: SeriesIdentity | undefined) {
  const { data: series = [] } = useSeries();

  return useMemo(() => {
    if (!candidate) {
      return false;
    }

    const keys = new Set(getSeriesExternalIdentityKeys(candidate));

    if (!keys.size) {
      return false;
    }

    return series.some((item) =>
      getSeriesExternalIdentityKeys(item).some((key) => keys.has(key))
    );
  }, [candidate, series]);
}

export default useExistingSeries;
