import React from 'react';
import Label from 'Components/Label';
import { kinds } from 'Helpers/Props';
import styles from './MetadataSourceProvider.css';

function Imdb() {
  return (
    <div className={styles.container}>
      <div className={styles.imdbBrand}>IMDb</div>

      <div className={styles.info}>
        <div className={styles.header}>
          <div
            className={styles.title}
            role="heading"
            aria-level={2}
            data-mv-heading="section"
          >
            IMDb
          </div>
          <Label kind={kinds.SUCCESS}>Active</Label>
          <Label kind={kinds.INFO}>Canonical Identity</Label>
        </div>

        <div className={styles.description}>
          IMDb is Media Vision&apos;s preferred canonical external identity for
          Series, Episodes, and Movies. Series and episode metadata is served by
          the private Media Vision IMDb metadata service.
        </div>

        <div className={styles.details}>
          <div>
            <span className={styles.detailLabel}>Role:</span> Primary identity
            and metadata
          </div>
          <div>
            <span className={styles.detailLabel}>Series support:</span> Active
          </div>
          <div>
            <span className={styles.detailLabel}>Episode identity:</span> IMDb
            tconst stored independently from TVDB
          </div>
          <div>
            <span className={styles.detailLabel}>Local record survival:</span>{' '}
            Provider-independent
          </div>
        </div>
      </div>
    </div>
  );
}

export default Imdb;
