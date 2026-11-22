import React, { useCallback, useRef, useState } from 'react';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import { icons } from 'Helpers/Props';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import MovieTagApiProvider from 'Movie/Tags/MovieTagApiProvider';
import { DownloadClientApiProvider } from 'Settings/DownloadClients/DownloadClients/DownloadClientApiContext';
import DownloadClients from 'Settings/DownloadClients/DownloadClients/DownloadClients';
import ManageDownloadClientsModal from 'Settings/DownloadClients/DownloadClients/Manage/ManageDownloadClientsModal';
import { useTestAllDownloadClients } from 'Settings/DownloadClients/DownloadClients/useDownloadClients';
import { RemotePathMappingApiProvider } from 'Settings/DownloadClients/RemotePathMappings/RemotePathMappingApiContext';
import RemotePathMappings from 'Settings/DownloadClients/RemotePathMappings/RemotePathMappings';
import SettingsToolbar from 'Settings/SettingsToolbar';
import {
  SaveCallback,
  SettingsStateChange,
} from 'typings/Settings/SettingsState';
import translate from 'Utilities/String/translate';
import MovieDownloadOptions from './MovieDownloadOptions';

function MovieDownloadClientSettingsContent() {
  const { testAllDownloadClients, isTestingAllDownloadClients } =
    useTestAllDownloadClients();
  const saveOptions = useRef<() => void>();
  const [isSaving, setIsSaving] = useState(false);
  const [hasPendingChanges, setHasPendingChanges] = useState(false);
  const [
    isManageDownloadClientsModalOpen,
    setIsManageDownloadClientsModalOpen,
  ] = useState(false);

  const handleSetChildSave = useCallback((saveCallback: SaveCallback) => {
    saveOptions.current = saveCallback;
  }, []);

  const handleChildStateChange = useCallback(
    ({ isSaving, hasPendingChanges }: SettingsStateChange) => {
      setIsSaving(isSaving);
      setHasPendingChanges(hasPendingChanges);
    },
    []
  );

  const handleSavePress = useCallback(() => {
    saveOptions.current?.();
  }, []);

  const handleManageDownloadClientsPress = useCallback(() => {
    setIsManageDownloadClientsModalOpen(true);
  }, []);

  const handleManageDownloadClientsModalClose = useCallback(() => {
    setIsManageDownloadClientsModalOpen(false);
  }, []);

  const handleTestAllClientsPress = useCallback(() => {
    testAllDownloadClients();
  }, [testAllDownloadClients]);

  return (
    <PageContent title={translate('DownloadClientSettings')}>
      <SettingsToolbar
        isSaving={isSaving}
        hasPendingChanges={hasPendingChanges}
        additionalButtons={
          <>
            <PageToolbarSeparator />

            <PageToolbarButton
              label={translate('TestAllClients')}
              iconName={icons.TEST}
              isSpinning={isTestingAllDownloadClients}
              onPress={handleTestAllClientsPress}
            />

            <PageToolbarButton
              label={translate('ManageClients')}
              iconName={icons.MANAGE}
              onPress={handleManageDownloadClientsPress}
            />
          </>
        }
        onSavePress={handleSavePress}
      />

      <PageContentBody>
        <DownloadClients />

        <MovieDownloadOptions
          setChildSave={handleSetChildSave}
          onChildStateChange={handleChildStateChange}
        />

        <RemotePathMappings />

        <ManageDownloadClientsModal
          isOpen={isManageDownloadClientsModalOpen}
          onModalClose={handleManageDownloadClientsModalClose}
        />
      </PageContentBody>
    </PageContent>
  );
}

function MovieDownloadClientSettingsPage() {
  return (
    <MovieTagApiProvider>
      <DownloadClientApiProvider
        path="/movie/downloadclient"
        apiRoot={MOVIE_API_ROOT}
      >
        <RemotePathMappingApiProvider
          path="/movie/remotepathmapping"
          apiRoot={MOVIE_API_ROOT}
        >
          <MovieDownloadClientSettingsContent />
        </RemotePathMappingApiProvider>
      </DownloadClientApiProvider>
    </MovieTagApiProvider>
  );
}

export default MovieDownloadClientSettingsPage;
