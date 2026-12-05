import React, { useCallback } from 'react';
import Alert from 'Components/Alert';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import { kinds, sizes } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import MovieRelease from './MovieRelease';
import MovieReleaseRow from './MovieReleaseRow';
import { useGrabMovieRelease, useMovieReleases } from './useMovieReleases';

const columns: Column[] = [
  { name: 'title', label: () => translate('Title'), isVisible: true },
  { name: 'indexer', label: () => 'Indexer', isVisible: true },
  { name: 'quality', label: () => translate('Quality'), isVisible: true },
  { name: 'size', label: () => translate('Size'), isVisible: true },
  {
    name: 'customFormatScore',
    label: () => translate('CustomFormatScore'),
    isVisible: true,
  },
  { name: 'status', label: () => translate('Status'), isVisible: true },
  { name: 'reason', label: () => translate('Reason'), isVisible: true },
  { name: 'actions', label: () => '', isVisible: true },
];

interface MovieReleaseSearchModalProps {
  movie: Pick<Movie, 'id' | 'title'> | null;
  isOpen: boolean;
  onModalClose: () => void;
}

function MovieReleaseSearchModal({
  movie,
  isOpen,
  onModalClose,
}: MovieReleaseSearchModalProps) {
  const movieId = movie?.id ?? 0;
  const { data, isFetching, error, refetch } = useMovieReleases(
    movieId,
    isOpen
  );
  const {
    grabMovieRelease,
    grabMovieReleaseOverride,
    isGrabbing,
    grabbedReleaseKeys,
    grabError,
  } = useGrabMovieRelease(movieId);

  const handleGrab = useCallback(
    (release: MovieRelease) => {
      grabMovieRelease(release);
    },
    [grabMovieRelease]
  );

  const handleOverrideGrab = useCallback(
    (release: MovieRelease) => {
      // No dialog: the authenticated server checks hard safety requirements.
      grabMovieReleaseOverride(release);
    },
    [grabMovieReleaseOverride]
  );

  const handleSearchAgain = useCallback(() => {
    refetch();
  }, [refetch]);

  return (
    <Modal isOpen={isOpen} size={sizes.EXTRA_LARGE} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>
          {translate('MovieInteractiveSearchTitle', {
            title: movie?.title ?? '',
          })}
        </ModalHeader>

        <ModalBody>
          {isFetching ? <LoadingIndicator /> : null}

          {!isFetching && error ? (
            <Alert kind={kinds.DANGER}>{getErrorMessage(error)}</Alert>
          ) : null}

          {grabError ? (
            <Alert kind={kinds.DANGER}>{getErrorMessage(grabError)}</Alert>
          ) : null}

          {!isFetching && !error && data.length === 0 ? (
            <Alert kind={kinds.INFO}>{translate('NoMovieReleasesFound')}</Alert>
          ) : null}

          {!isFetching && !error && data.length > 0 ? (
            <Table columns={columns}>
              <TableBody>
                {data.map((release) => (
                  <MovieReleaseRow
                    key={`${release.indexerId}-${release.guid}`}
                    release={release}
                    isGrabbing={isGrabbing}
                    isGrabbed={grabbedReleaseKeys.has(
                      `${release.indexerId}-${release.guid}`
                    )}
                    onGrab={handleGrab}
                    onOverrideGrab={handleOverrideGrab}
                  />
                ))}
              </TableBody>
            </Table>
          ) : null}
        </ModalBody>

        <ModalFooter>
          <Button isDisabled={isFetching} onPress={handleSearchAgain}>
            {translate('SearchAgain')}
          </Button>
          <Button onPress={onModalClose}>{translate('Close')}</Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default MovieReleaseSearchModal;
