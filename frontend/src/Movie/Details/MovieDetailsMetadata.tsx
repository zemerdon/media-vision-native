import React, { useMemo } from 'react';
import Alert from 'Components/Alert';
import Link from 'Components/Link/Link';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import { kinds } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import translate from 'Utilities/String/translate';
import movieAlternateTitleDisplay from './movieAlternateTitleDisplay';
import styles from './MovieDetailsMetadata.css';
import {
  MovieCredit,
  useMovieCredits,
  useMovieExtraFiles,
} from './useMovieDetailsMetadata';

interface Props {
  movie: Movie;
}

function dateOnly(value?: string | null) {
  if (!value) {
    return null;
  }

  const separator = value.indexOf('T');
  return separator > 0 ? value.slice(0, separator) : value;
}

function creditDescription(credit: MovieCredit) {
  if (credit.type === 'cast') {
    return credit.character ?? credit.category ?? '';
  }

  return credit.job ?? credit.department ?? credit.category ?? '';
}

function MovieDetailsMetadata({ movie }: Props) {
  const {
    data: credits,
    isFetching: creditsFetching,
    isFetched: creditsFetched,
    error: creditsError,
  } = useMovieCredits(movie.id);
  const {
    data: extraFiles,
    isFetching: extraFilesFetching,
    isFetched: extraFilesFetched,
    error: extraFilesError,
  } = useMovieExtraFiles(movie.id);

  const cast = useMemo(
    () =>
      credits
        .filter((credit) => credit.type === 'cast')
        .sort((left, right) => left.order - right.order),
    [credits]
  );
  const crew = useMemo(
    () =>
      credits
        .filter((credit) => credit.type === 'crew')
        .sort((left, right) => left.order - right.order),
    [credits]
  );

  const alternateTitles = useMemo(
    () => movieAlternateTitleDisplay(
      movie.alternateTitles ?? [], movie.title, movie.originalTitle),
    [movie.alternateTitles, movie.title, movie.originalTitle]
  );

  const releaseDates = [
    [translate('InCinemas'), dateOnly(movie.inCinemas)],
    [translate('DigitalRelease'), dateOnly(movie.digitalRelease)],
    [translate('PhysicalRelease'), dateOnly(movie.physicalRelease)],
  ].filter(([, value]) => value);

  return (
    <>
      <section>
        <h2>{translate('MovieDetails')}</h2>
        <dl>
          {(movie.imdbRating ?? 0) > 0 ? (
            <>
              <dt>IMDb {translate('Rating')}</dt>
              <dd>
                {movie.imdbRating?.toFixed(1)}/10
                {(movie.imdbVotes ?? 0) > 0 ? (
                  <span>
                    {' '}
                    (
                    {translate('CountVotes', {
                      votes: (movie.imdbVotes ?? 0).toLocaleString(),
                    })}
                    )
                  </span>
                ) : null}
              </dd>
            </>
          ) : null}

          {movie.studio ? (
            <>
              <dt>{translate('Studio')}</dt>
              <dd>{movie.studio}</dd>
            </>
          ) : null}

          {movie.originalLanguage ? (
            <>
              <dt>{translate('OriginalLanguage')}</dt>
              <dd>{movie.originalLanguage}</dd>
            </>
          ) : null}

          {movie.keywords?.length ? (
            <>
              <dt>{translate('Keywords')}</dt>
              <dd>{movie.keywords.join(', ')}</dd>
            </>
          ) : null}

          {movie.certification ? (
            <>
              <dt>{translate('Certification')}</dt>
              <dd>{movie.certification}</dd>
            </>
          ) : null}

          {movie.collection?.title ? (
            <>
              <dt>{translate('Collection')}</dt>
              <dd>{movie.collection.title}</dd>
            </>
          ) : null}

          {releaseDates.map(([label, value]) => (
            <React.Fragment key={label}>
              <dt>{label}</dt>
              <dd>{value}</dd>
            </React.Fragment>
          ))}
        </dl>
      </section>

      {alternateTitles.length ? (
        <section>
          <h2>{translate('AlternateTitles')}</h2>
          <ul className={styles.alternateTitles}>
            {alternateTitles.map((alternateTitle) => (
              <li key={alternateTitle.title.toLowerCase()}>
                <strong>{alternateTitle.title}</strong>
                {alternateTitle.region ? (
                  <span> ({alternateTitle.region})</span>
                ) : null}
              </li>
            ))}
          </ul>
        </section>
      ) : null}

      <section>
        <h2>{translate('Credits')}</h2>

        {creditsFetching && !creditsFetched ? <LoadingIndicator /> : null}

        {!creditsFetching && creditsError ? (
          <Alert kind={kinds.DANGER}>
            {translate('MovieCreditsLoadError')}
          </Alert>
        ) : null}

        {creditsFetched && !creditsError && credits.length ? (
          <div className={styles.creditsGrid}>
            {cast.length ? (
              <div>
                <h3>{translate('Cast')}</h3>
                <ul className={styles.creditList}>
                  {cast.map((credit) => (
                    <li key={credit.id}>
                      <Link
                        to={`https://www.imdb.com/name/${credit.personImdbId}/`}
                        target="_blank"
                      >
                        {credit.personName}
                      </Link>
                      {creditDescription(credit) ? (
                        <span> — {creditDescription(credit)}</span>
                      ) : null}
                    </li>
                  ))}
                </ul>
              </div>
            ) : null}

            {crew.length ? (
              <div>
                <h3>{translate('Crew')}</h3>
                <ul className={styles.creditList}>
                  {crew.map((credit) => (
                    <li key={credit.id}>
                      <Link
                        to={`https://www.imdb.com/name/${credit.personImdbId}/`}
                        target="_blank"
                      >
                        {credit.personName}
                      </Link>
                      {creditDescription(credit) ? (
                        <span> — {creditDescription(credit)}</span>
                      ) : null}
                    </li>
                  ))}
                </ul>
              </div>
            ) : null}
          </div>
        ) : null}

        {creditsFetched && !creditsError && !credits.length ? (
          <div>{translate('NoMovieCredits')}</div>
        ) : null}
      </section>

      <section>
        <h2>{translate('ExtraFiles')}</h2>

        {extraFilesFetching && !extraFilesFetched ? <LoadingIndicator /> : null}

        {!extraFilesFetching && extraFilesError ? (
          <Alert kind={kinds.DANGER}>
            {translate('MovieExtraFilesLoadError')}
          </Alert>
        ) : null}

        {extraFilesFetched && !extraFilesError && extraFiles.length ? (
          <ul>
            {extraFiles.map((file) => (
              <li key={[file.type, file.id].join('-')}>
                <code>{file.relativePath}</code>
                <span> — {file.type}</span>
              </li>
            ))}
          </ul>
        ) : null}

        {extraFilesFetched && !extraFilesError && !extraFiles.length ? (
          <div>{translate('NoMovieExtraFiles')}</div>
        ) : null}
      </section>
    </>
  );
}

export default MovieDetailsMetadata;
