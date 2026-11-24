import Series from './Series';

/**
 * A candidate's ownership is determined by metadataSource, not by which
 * secondary cross-reference happened to be present in a search response.
 * Never silently present a cross-reference ID as the primary provider ID.
 */
export default function getSeriesLookupSourceDescription(
  series: Pick<Series, 'metadataSource' | 'tvdbId' | 'imdbId' | 'tmdbId'>
): string {
  const { metadataSource, tvdbId, imdbId, tmdbId } = series;
  const validImdb = /^tt\d{7,}$/i.test(imdbId ?? '') ? imdbId : undefined;

  if (metadataSource === 'tvdb') {
    return [
      `Source: TVDb · TVDb ID: ${tvdbId > 0 ? tvdbId : 'unavailable'}`,
      validImdb ? `IMDb reference: ${validImdb}` : undefined,
    ]
      .filter(Boolean)
      .join(' · ');
  }

  if (metadataSource === 'imdb') {
    return [
      `Source: IMDb · IMDb ID: ${validImdb ?? 'unavailable'}`,
      tvdbId > 0 ? `TVDb reference: ${tvdbId}` : undefined,
    ]
      .filter(Boolean)
      .join(' · ');
  }

  if (metadataSource === 'tmdb') {
    return [
      `Source: TMDb · TMDb ID: ${tmdbId > 0 ? tmdbId : 'unavailable'}`,
      validImdb ? `IMDb reference: ${validImdb}` : undefined,
    ]
      .filter(Boolean)
      .join(' · ');
  }

  return 'Source: unavailable';
}
