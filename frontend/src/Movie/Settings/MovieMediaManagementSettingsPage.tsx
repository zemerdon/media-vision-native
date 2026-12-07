import React, { useCallback, useRef, useState } from 'react';
import FieldSet from 'Components/FieldSet';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import MovieNaming from 'Settings/MediaManagement/MovieNaming/MovieNaming';
import AddMovieRootFolder from 'Settings/MediaManagement/MovieRootFolder/AddMovieRootFolder';
import MovieRootFolders from 'Settings/MediaManagement/MovieRootFolder/MovieRootFolders';
import SettingsToolbar from 'Settings/SettingsToolbar';
import { SettingsStateChange } from 'typings/Settings/SettingsState';
import translate from 'Utilities/String/translate';
import MovieMediaManagementOptions from './MovieMediaManagementOptions';

function MovieMediaManagementSettingsPage() {
  const [movieNaming, setMovieNaming] = useState<SettingsStateChange>({
    isSaving: false,
    hasPendingChanges: false,
  });
  const [mediaManagement, setMediaManagement] = useState<SettingsStateChange>({
    isSaving: false,
    hasPendingChanges: false,
  });

  const saveSettings = useRef<{
    naming: () => void;
    mediaManagement: () => void;
  }>({
    naming: () => {},
    mediaManagement: () => {},
  });

  const handleSetMovieNamingSave = useCallback((saveCallback: () => void) => {
    saveSettings.current.naming = saveCallback;
  }, []);

  const handleSetMediaManagementSave = useCallback(
    (saveCallback: () => void) => {
      saveSettings.current.mediaManagement = saveCallback;
    },
    []
  );

  const handleSavePress = useCallback(() => {
    saveSettings.current.naming();
    saveSettings.current.mediaManagement();
  }, []);

  return (
    <PageContent title={translate('MediaManagementSettings')}>
      <SettingsToolbar
        isSaving={movieNaming.isSaving || mediaManagement.isSaving}
        hasPendingChanges={
          movieNaming.hasPendingChanges || mediaManagement.hasPendingChanges
        }
        onSavePress={handleSavePress}
      />

      <PageContentBody>
        <MovieNaming
          setChildSave={handleSetMovieNamingSave}
          onChildStateChange={setMovieNaming}
        />

        <MovieMediaManagementOptions
          setChildSave={handleSetMediaManagementSave}
          onChildStateChange={setMediaManagement}
        />

        <FieldSet legend={translate('MovieRootFolders')}>
          <MovieRootFolders />
          <AddMovieRootFolder />
        </FieldSet>
      </PageContentBody>
    </PageContent>
  );
}

export default MovieMediaManagementSettingsPage;
