import React from 'react';
import Button from 'Components/Link/Button';
import { kinds } from 'Helpers/Props';
import styles from 'Series/NoSeries.css';
import translate from 'Utilities/String/translate';

interface Props {
  totalItems: number;
}

function NoMovies({ totalItems }: Props) {
  if (totalItems > 0) {
    return (
      <div className={styles.message}>
        {translate('AllMoviesAreHiddenByTheAppliedFilter')}
      </div>
    );
  }

  return (
    <div>
      <div className={styles.message}>
        {translate('NoMoviesFoundImportOrAdd')}
      </div>

      <div className={styles.buttonContainer}>
        <Button to="/movies/import" kind={kinds.PRIMARY}>
          {translate('LibraryImport')}
        </Button>
      </div>

      <div className={styles.buttonContainer}>
        <Button to="/movies/add" kind={kinds.PRIMARY}>
          {translate('AddNewMovie')}
        </Button>
      </div>
    </div>
  );
}

export default NoMovies;
