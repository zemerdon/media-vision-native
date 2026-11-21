import React, { useMemo } from 'react';
import FieldSet from 'Components/FieldSet';
import Button from 'Components/Link/Button';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { kinds } from 'Helpers/Props';
import { useMovieImportLists } from 'Movie/ImportLists/useMovieImportLists';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import { useMovieConnections } from 'Movie/Notifications/useMovieConnections';
import { useMovieReleaseProfiles } from 'Movie/Profiles/Release/useMovieReleaseProfiles';
import { useMovies } from 'Movie/useMovies';
import { DelayProfile } from 'Settings/Profiles/Delay/useDelayProfiles';
import { useSortedAutoTaggings } from 'Settings/Tags/AutoTagging/useAutoTaggings';
import TagDetailsDelayProfile from 'Settings/Tags/Details/TagDetailsDelayProfile';
import styles from 'Settings/Tags/Details/TagDetailsModalContent.css';
import { useProviderSettings } from 'Settings/useProviderSettings';
import Provider from 'typings/Provider';
import translate from 'Utilities/String/translate';
import { useMovieTagDetail } from './useMovieTagDetails';

interface NamedProvider extends Provider {
  name: string;
}

function namesForIds(
  ids: number[],
  items: ReadonlyArray<{ id: number; name?: string; title?: string }>
) {
  return items
    .filter((item) => ids.includes(item.id))
    .map((item) => ({
      id: item.id,
      name: item.name ?? item.title ?? String(item.id),
    }));
}

interface Props {
  id: number;
  label: string;
  onModalClose: () => void;
  onDeletePress: () => void;
}

function MovieTagDetailsModalContent({
  id,
  label,
  onModalClose,
  onDeletePress,
}: Props) {
  const details = useMovieTagDetail(id);
  const { data: movies } = useMovies();
  const { data: indexers } = useProviderSettings<NamedProvider>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/indexer',
  });
  const { data: downloadClients } = useProviderSettings<NamedProvider>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/downloadclient',
  });
  const { data: importLists } = useMovieImportLists();
  const { data: connections } = useMovieConnections();
  const { data: delayProfiles } = useProviderSettings<DelayProfile>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/delayprofile',
  });
  const { data: releaseProfiles } = useMovieReleaseProfiles();
  const { data: autoTaggings } = useSortedAutoTaggings();

  const matchedMovies = useMemo(
    () =>
      movies
        .filter((movie) => details.movieIds.includes(movie.id))
        .sort((a, b) => a.sortTitle.localeCompare(b.sortTitle)),
    [details.movieIds, movies]
  );
  const matchedIndexers = namesForIds(details.indexerIds, indexers);
  const matchedDownloadClients = namesForIds(
    details.downloadClientIds,
    downloadClients
  );
  const matchedImportLists = namesForIds(details.importListIds, importLists);
  const matchedConnections = namesForIds(details.notificationIds, connections);
  const matchedDelayProfiles = delayProfiles.filter((item) =>
    details.delayProfileIds.includes(item.id)
  );
  const matchedReleaseProfiles = releaseProfiles.filter((item) =>
    details.releaseProfileIds.includes(item.id)
  );
  const matchedAutoTaggings = autoTaggings.filter((item) =>
    details.autoTaggingIds.includes(item.id)
  );

  const isTagUsed =
    matchedMovies.length > 0 ||
    matchedIndexers.length > 0 ||
    matchedDownloadClients.length > 0 ||
    matchedImportLists.length > 0 ||
    matchedConnections.length > 0 ||
    matchedDelayProfiles.length > 0 ||
    matchedReleaseProfiles.length > 0 ||
    matchedAutoTaggings.length > 0;

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>{translate('TagDetails', { label })}</ModalHeader>

      <ModalBody>
        {isTagUsed ? null : (
          <div>{translate('TagIsNotUsedAndCanBeDeleted')}</div>
        )}

        {matchedMovies.length ? (
          <FieldSet legend={translate('Movies')}>
            {matchedMovies.map((item) => (
              <div key={item.id}>{item.title}</div>
            ))}
          </FieldSet>
        ) : null}

        {matchedDelayProfiles.length ? (
          <FieldSet legend={translate('DelayProfiles')}>
            {matchedDelayProfiles.map((item) => (
              <TagDetailsDelayProfile
                key={item.id}
                preferredProtocol={item.preferredProtocol}
                enableUsenet={item.enableUsenet}
                enableTorrent={item.enableTorrent}
                usenetDelay={item.usenetDelay}
                torrentDelay={item.torrentDelay}
              />
            ))}
          </FieldSet>
        ) : null}

        {matchedReleaseProfiles.length ? (
          <FieldSet legend={translate('ReleaseProfiles')}>
            {matchedReleaseProfiles.map((item) => (
              <div key={item.id}>{item.name || item.id}</div>
            ))}
          </FieldSet>
        ) : null}

        {matchedAutoTaggings.length ? (
          <FieldSet legend={translate('AutoTagging')}>
            {matchedAutoTaggings.map((item) => (
              <div key={item.id}>{item.name}</div>
            ))}
          </FieldSet>
        ) : null}

        {matchedConnections.length ? (
          <FieldSet legend={translate('Connections')}>
            {matchedConnections.map((item) => (
              <div key={item.id}>{item.name}</div>
            ))}
          </FieldSet>
        ) : null}

        {matchedImportLists.length ? (
          <FieldSet legend={translate('ImportLists')}>
            {matchedImportLists.map((item) => (
              <div key={item.id}>{item.name}</div>
            ))}
          </FieldSet>
        ) : null}

        {matchedIndexers.length ? (
          <FieldSet legend={translate('Indexers')}>
            {matchedIndexers.map((item) => (
              <div key={item.id}>{item.name}</div>
            ))}
          </FieldSet>
        ) : null}

        {matchedDownloadClients.length ? (
          <FieldSet legend={translate('DownloadClients')}>
            {matchedDownloadClients.map((item) => (
              <div key={item.id}>{item.name}</div>
            ))}
          </FieldSet>
        ) : null}
      </ModalBody>

      <ModalFooter>
        <Button
          className={styles.deleteButton}
          kind={kinds.DANGER}
          title={
            isTagUsed ? translate('TagCannotBeDeletedWhileInUse') : undefined
          }
          isDisabled={isTagUsed}
          onPress={onDeletePress}
        >
          {translate('Delete')}
        </Button>

        <Button onPress={onModalClose}>{translate('Close')}</Button>
      </ModalFooter>
    </ModalContent>
  );
}

export default MovieTagDetailsModalContent;
