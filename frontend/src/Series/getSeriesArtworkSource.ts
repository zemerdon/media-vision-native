import { Image, SeriesMetadataSource } from './Series';

export type SeriesArtworkSource = 'tvdb' | 'tmdb' | 'mvapi';
export type ImdbArtworkSetting = 'tvdb' | 'mvartwork' | 'disabled';

export interface SeriesArtworkAttribution {
  provider: SeriesArtworkSource;
  detail: string;
}

function knownRemoteProvider(
  remoteUrl: string | undefined
): 'tvdb' | 'tmdb' | null {
  if (!remoteUrl) {
    return null;
  }

  try {
    const url = new URL(remoteUrl);

    if (!['http:', 'https:'].includes(url.protocol)) {
      return null;
    }

    const hostname = url.hostname.toLowerCase();

    if (hostname === 'thetvdb.com' || hostname.endsWith('.thetvdb.com')) {
      return 'tvdb';
    }

    if (
      hostname === 'themoviedb.org' ||
      hostname.endsWith('.themoviedb.org') ||
      hostname === 'tmdb.org' ||
      hostname.endsWith('.tmdb.org')
    ) {
      return 'tmdb';
    }
  } catch {
    // Unrecognised/legacy relative URL does not prove a provider.
  }

  return null;
}

export default function getSeriesArtworkSource(
  images: Image[] | undefined,
  metadataSource: SeriesMetadataSource,
  imdbArtworkSetting?: ImdbArtworkSetting
): SeriesArtworkAttribution | null {
  const artwork = (images ?? []).filter(
    (image) =>
      (image.coverType === 'poster' || image.coverType === 'fanart') &&
      Boolean(image.url || image.remoteUrl)
  );

  if (artwork.length === 0) {
    return null;
  }

  const poster = artwork.find((image) => image.coverType === 'poster');
  const primaryArtwork = poster ?? artwork[0];

  // The proxy can return trusted fallback content when MVArtwork is offline.
  if (primaryArtwork.url?.includes('/ArtworkProxy/series/')) {
    return {
      provider: 'mvapi',
      detail: 'Artwork: MV-API (selected cache; may use trusted fallback)',
    };
  }

  const verifiedHost = knownRemoteProvider(primaryArtwork.remoteUrl);

  if (verifiedHost) {
    return {
      provider: verifiedHost,
      detail: `Artwork: ${
        verifiedHost === 'tvdb' ? 'TheTVDB' : 'TMDb'
      } (verified image host)`,
    };
  }

  if (metadataSource === 'tvdb') {
    return { provider: 'tvdb', detail: 'Artwork: TheTVDB (Series provider)' };
  }

  if (metadataSource === 'tmdb') {
    return { provider: 'tmdb', detail: 'Artwork: TMDb (Series provider)' };
  }

  if (metadataSource === 'imdb') {
    if (imdbArtworkSetting === 'tvdb') {
      return {
        provider: 'tvdb',
        detail: 'Artwork: TheTVDB (selected for IMDb-owned Series)',
      };
    }

    if (imdbArtworkSetting === 'mvartwork') {
      return {
        provider: 'mvapi',
        detail: 'Artwork: MV-API (selected cache; may use trusted fallback)',
      };
    }
  }

  // Unverifiable/disabled selection: never invent artwork provenance.
  return null;
}
