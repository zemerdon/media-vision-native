import classNames from 'classnames';
import React from 'react';
import ProgressBar from 'Components/ProgressBar';
import { kinds, sizes } from 'Helpers/Props';
import styles from './MovieIndexProgressBar.css';
import { MovieQueueItem } from 'Movie/Activity/MovieActivity';
import translate from 'Utilities/String/translate';

interface Props {
  monitored: boolean;
  movieFileCount: number;
  isDownloading: boolean;
  queueItems?: MovieQueueItem[];
  width: number;
  detailedProgressBar: boolean;
  isStandalone: boolean;
}

function MovieIndexProgressBar({
  monitored,
  movieFileCount,
  isDownloading,
  queueItems = [],
  width,
  detailedProgressBar,
  isStandalone,
}: Props) {
  const current = queueItems.find(
    (item) => item.state === 'downloading' && item.size > 0
  ) ?? queueItems.find((item) => item.size > 0);
  const queuePercent = current && current.size > 0
    ? Math.max(0, Math.min(100, (1 - current.sizeLeft / current.size) * 100))
    : 0;
  const progress = isDownloading ? queuePercent : movieFileCount > 0 ? 100 : 0;

  let kind: 'warning' | 'purple' | 'success' | 'danger' = kinds.WARNING;

  if (isDownloading) {
    kind = kinds.PURPLE;
  } else if (movieFileCount > 0) {
    kind = kinds.SUCCESS;
  } else if (monitored) {
    kind = kinds.DANGER;
  }

  const text = isDownloading
    ? 'Downloading ' + (current ? queuePercent.toFixed(0) + '%' : '')
    : movieFileCount > 0
      ? String(movieFileCount) + ' / ' + String(movieFileCount)
      : '0 / 1';

  return (
    <ProgressBar
      className={classNames(
        styles.progressBar,
        isDownloading && styles.downloading
      )}
      containerClassName={isStandalone ? undefined : styles.progress}
      progress={progress}
      kind={kind}
      size={detailedProgressBar ? sizes.MEDIUM : sizes.SMALL}
      showText={detailedProgressBar}
      text={text}
      title={
        isDownloading
          ? 'Downloading' + (current ? ' — ' + queuePercent.toFixed(1) + '%' : '')
          : movieFileCount > 0
            ? translate('Files')
            : translate('Missing')
      }
      width={width}
    />
  );
}

export default MovieIndexProgressBar;
