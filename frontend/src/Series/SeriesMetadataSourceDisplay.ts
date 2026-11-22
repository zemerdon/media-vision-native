import { kinds } from 'Helpers/Props';
import { SeriesMetadataSource } from './Series';

export function getSeriesMetadataSourceDisplayName(
  metadataSource: SeriesMetadataSource
) {
  switch (metadataSource) {
    case 'imdb':
      return 'IMDb';
    case 'tmdb':
      return 'TMDB';
    case 'tvdb':
    default:
      return 'TheTVDB';
  }
}

export function getSeriesMetadataSourceKind(
  metadataSource: SeriesMetadataSource
): 'warning' | 'success' | 'info' {
  switch (metadataSource) {
    case 'imdb':
      return kinds.WARNING;
    case 'tmdb':
      return kinds.SUCCESS;
    case 'tvdb':
    default:
      return kinds.INFO;
  }
}
