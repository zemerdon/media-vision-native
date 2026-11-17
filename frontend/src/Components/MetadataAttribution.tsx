import React from 'react';
import Link from 'Components/Link/Link';
import { SeriesMetadataSource } from 'Series/Series';
import { getSeriesMetadataSourceDisplayName } from 'Series/SeriesMetadataSourceDisplay';
import translate from 'Utilities/String/translate';
import styles from './MetadataAttribution.css';

interface MetadataAttributionProps {
  metadataSource: SeriesMetadataSource;
}

export default function MetadataAttribution({
  metadataSource,
}: MetadataAttributionProps) {
  const provider = getSeriesMetadataSourceDisplayName(metadataSource);

  return (
    <div className={styles.container}>
      <Link className={styles.attribution} to="/series/settings/metadatasource">
        {translate('MetadataSource')}: {provider}
      </Link>
    </div>
  );
}
