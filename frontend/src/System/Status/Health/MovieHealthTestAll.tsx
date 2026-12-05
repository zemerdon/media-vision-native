import React, { useCallback } from 'react';
import SpinnerIconButton from 'Components/Link/SpinnerIconButton';
import { icons } from 'Helpers/Props';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import { DownloadClientApiProvider } from 'Settings/DownloadClients/DownloadClients/DownloadClientApiContext';
import { useTestAllDownloadClients } from 'Settings/DownloadClients/DownloadClients/useDownloadClients';
import { IndexerApiProvider } from 'Settings/Indexers/IndexerApiContext';
import { useTestAllIndexers } from 'Settings/Indexers/useIndexers';
import translate from 'Utilities/String/translate';

function MovieIndexersTestAll() {
  const { testAllIndexers, isTestingAllIndexers } = useTestAllIndexers();
  const handlePress = useCallback(() => testAllIndexers(), [testAllIndexers]);
  return (
    <SpinnerIconButton
      name={icons.TEST}
      title={translate('TestAll')}
      isSpinning={isTestingAllIndexers}
      onPress={handlePress}
    />
  );
}

function MovieClientsTestAll() {
  const { testAllDownloadClients, isTestingAllDownloadClients } =
    useTestAllDownloadClients();
  const handlePress = useCallback(
    () => testAllDownloadClients(),
    [testAllDownloadClients]
  );
  return (
    <SpinnerIconButton
      name={icons.TEST}
      title={translate('TestAll')}
      isSpinning={isTestingAllDownloadClients}
      onPress={handlePress}
    />
  );
}

function MovieHealthTestAll({ source }: { source: string }) {
  if (source === 'MovieIndexerStatusCheck') {
    return (
      <IndexerApiProvider path="/movie/indexer" apiRoot={MOVIE_API_ROOT}>
        <MovieIndexersTestAll />
      </IndexerApiProvider>
    );
  }

  if (source === 'MovieDownloadClientStatusCheck') {
    return (
      <DownloadClientApiProvider
        path="/movie/downloadclient"
        apiRoot={MOVIE_API_ROOT}
      >
        <MovieClientsTestAll />
      </DownloadClientApiProvider>
    );
  }

  return null;
}

export default MovieHealthTestAll;
