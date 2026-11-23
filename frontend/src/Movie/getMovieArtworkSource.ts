import { MovieImage, MovieMetadataSource } from './Movie';

export type MovieArtworkSetting = 'tmdb' | 'mvartwork' | 'disabled';
export interface MovieArtworkAttribution {
  provider: 'tmdb' | 'mvapi';
  detail: string;
}

function verifiedTmdbHost(remoteUrl: string | undefined): boolean {
  if (!remoteUrl) {
    return false;
  }

  try {
    const url = new URL(remoteUrl);
    const hostname = url.hostname.toLowerCase();

    return (
      (url.protocol === 'https:' || url.protocol === 'http:') &&
      (hostname === 'image.tmdb.org' ||
        hostname === 'themoviedb.org' ||
        hostname.endsWith('.themoviedb.org') ||
        hostname === 'tmdb.org' ||
        hostname.endsWith('.tmdb.org'))
    );
  } catch {
    return false;
  }
}

export default function getMovieArtworkSource(
  images: MovieImage[] | undefined,
  metadataSource: MovieMetadataSource,
  artworkSetting?: MovieArtworkSetting
): MovieArtworkAttribution | null {
  const available = (images ?? []).filter(
    (image) =>
      (image.coverType === 'poster' || image.coverType === 'fanart') &&
      Boolean(image.url || image.remoteUrl)
  );
  const primary =
    available.find((image) => image.coverType === 'poster') ?? available[0];

  if (!primary) {
    return null;
  }

  if (primary.url?.includes('/ArtworkProxy/movie/')) {
    return {
      provider: 'mvapi',
      detail: 'Artwork: MV-API (selected cache; may use trusted fallback)',
    };
  }

  if (verifiedTmdbHost(primary.remoteUrl)) {
    return {
      provider: 'tmdb',
      detail: 'Artwork: TMDb (verified image host)',
    };
  }

  if (metadataSource === 'tmdb') {
    return {
      provider: 'tmdb',
      detail: 'Artwork: TMDb (Movie provider; locally cached)',
    };
  }

  if (metadataSource === 'imdb' && artworkSetting === 'mvartwork') {
    return {
      provider: 'mvapi',
      detail: 'Artwork: MV-API (selected cache; may use trusted fallback)',
    };
  }

  if (metadataSource === 'imdb' && artworkSetting === 'tmdb') {
    return {
      provider: 'tmdb',
      detail: 'Artwork: TMDb (selected Movie artwork provider; locally cached)',
    };
  }

  // Never infer an external source from a local cover path alone.
  return null;
}
