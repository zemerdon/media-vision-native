import React from 'react';
import DescriptionList from 'Components/DescriptionList/DescriptionList';
import DescriptionListItem from 'Components/DescriptionList/DescriptionListItem';
import { useMovieQueue } from 'Movie/Activity/useMovieActivity';
import { useMovies } from 'Movie/useMovies';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import styles from './MovieIndexFooter.css';

function MovieIndexFooter() {
  const { data: movies } = useMovies();
  const { data: queue } = useMovieQueue();

  const count = movies.length;
  const monitored = movies.filter((movie) => movie.monitored).length;
  const files = movies.reduce(
    (total, movie) => total + movie.movieFileCount,
    0
  );
  const totalFileSize = movies.reduce(
    (total, movie) => total + movie.sizeOnDisk,
    0
  );

  return (
    <div className={styles.footer}>
      <div>
        <div className={styles.legendItem}>
          <div className={styles.available} />
          <div>{translate('Files')}</div>
        </div>
        <div className={styles.legendItem}>
          <div className={styles.missingMonitored} />
          <div>
            {translate('Missing')} ({translate('Monitored')})
          </div>
        </div>
        <div className={styles.legendItem}>
          <div className={styles.missingUnmonitored} />
          <div>
            {translate('Missing')} ({translate('Unmonitored')})
          </div>
        </div>
        <div className={styles.legendItem}>
          <div className={styles.downloading} />
          <div>{translate('Downloading')}</div>
        </div>
      </div>

      <div className={styles.statistics}>
        <DescriptionList>
          <DescriptionListItem title={translate('Movies')} data={count} />
        </DescriptionList>

        <DescriptionList>
          <DescriptionListItem
            title={translate('Monitored')}
            data={monitored}
          />
          <DescriptionListItem
            title={translate('Unmonitored')}
            data={count - monitored}
          />
        </DescriptionList>

        <DescriptionList>
          <DescriptionListItem title={translate('Files')} data={files} />
          <DescriptionListItem
            title={translate('Downloading')}
            data={queue.length}
          />
        </DescriptionList>

        <DescriptionList>
          <DescriptionListItem
            title={translate('TotalFileSize')}
            data={formatBytes(totalFileSize)}
          />
        </DescriptionList>
      </div>
    </div>
  );
}

export default MovieIndexFooter;
