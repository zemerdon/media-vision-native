import React from 'react';
import Label from 'Components/Label';
import useTheme from 'Helpers/Hooks/useTheme';
import { kinds } from 'Helpers/Props';
import styles from './MetadataSourceProvider.css';

function TheTvdb() {
  const theme = useTheme();

  return (
    <div className={styles.container}>
      <img
        className={styles.image}
        src={`${window.MediaVision.urlBase}/Content/Images/thetvdb-${theme}.png`}
      />

      <div className={styles.info}>
        <div className={styles.header}>
          <div
            className={styles.title}
            role="heading"
            aria-level={2}
            data-mv-heading="section"
          >
            TheTVDB
          </div>
          <Label kind={kinds.DEFAULT}>Optional</Label>
          <Label kind={kinds.INFO}>Compatibility &amp; Enrichment</Label>
        </div>

        <div className={styles.description}>
          TheTVDB is an optional Series compatibility and enrichment provider.
          Media Vision does not require a TVDB ID for a Series to exist,
          refresh, search, download, or import.
        </div>

        <div className={styles.details}>
          <div>
            <span className={styles.detailLabel}>Role:</span> Compatibility
            mappings and optional enrichment
          </div>
          <div>
            <span className={styles.detailLabel}>Required for Series:</span> No
          </div>
          <div>
            <span className={styles.detailLabel}>Canonical identity:</span> No
          </div>
          <div>
            <span className={styles.detailLabel}>Failure behavior:</span>{' '}
            Non-destructive
          </div>
        </div>
      </div>
    </div>
  );
}

export default TheTvdb;
