import React from 'react';
import styles from './SourceBadge.css';

export type ProviderSource = 'imdb' | 'tvdb' | 'tmdb' | 'mvapi';

export interface SourceBadgeProps {
  provider: ProviderSource;
  purpose: 'metadata' | 'artwork';
  detail?: string;
  className?: string;
}

const names: Record<ProviderSource, string> = {
  imdb: 'IMDb',
  tvdb: 'TVDb',
  tmdb: 'TMDb',
  mvapi: 'MV-API',
};

export default function SourceBadge({
  provider,
  purpose,
  detail,
  className,
}: SourceBadgeProps) {
  const title =
    detail ??
    (purpose === 'artwork' ? 'Artwork: ' : 'Metadata: ') + names[provider];
  const isArtwork = purpose === 'artwork';
  const logoUrl = [
    window.MediaVision.urlBase,
    'Content/Images/media-vision-icon.svg',
  ].join('/');

  return (
    <span
      className={[styles.badge, styles[provider], className]
        .filter(Boolean)
        .join(' ')}
      title={title}
      aria-label={title}
      data-source-purpose={purpose}
      data-source-provider={provider}
    >
      {isArtwork &&
        (provider === 'mvapi' ? (
          <img
            className={styles.mvIcon}
            src={logoUrl}
            alt=""
            aria-hidden="true"
          />
        ) : (
          <svg
            className={styles.artworkIcon}
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            strokeWidth="1.75"
            aria-hidden="true"
          >
            <rect x="3.5" y="4.5" width="17" height="15" rx="2" />
            <circle cx="8.5" cy="9" r="1.5" />
            <path d="m4.5 17 5.5-5 3.5 3 3-2 3 3" />
          </svg>
        ))}
      <span>{names[provider]}</span>
    </span>
  );
}
