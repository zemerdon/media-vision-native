import React, { useCallback, useRef, useState } from 'react';
import FieldSet from 'Components/FieldSet';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageSectionContent from 'Components/Page/PageSectionContent';
import MovieMetadataOptions from 'Movie/Settings/MovieMetadataOptions';
import styles from 'Settings/Metadata/Metadata/Metadatas.css';
import SettingsToolbar from 'Settings/SettingsToolbar';
import {
  SaveCallback,
  SettingsStateChange,
} from 'typings/Settings/SettingsState';
import translate from 'Utilities/String/translate';
import MovieMetadataCard from './MovieMetadataCard';
import { useSortedMovieMetadata } from './useMovieMetadata';

function MovieMetadataSettingsPage() {
  const { data, isFetching, isFetched, error } = useSortedMovieMetadata();
  const saveOptions = useRef<() => void>();
  const [isSaving, setIsSaving] = useState(false);
  const [hasPendingChanges, setHasPendingChanges] = useState(false);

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

  return (
    <PageContent title={translate('MetadataSettings')}>
      <SettingsToolbar
        showSave={true}
        isSaving={isSaving}
        hasPendingChanges={hasPendingChanges}
        onSavePress={handleSavePress}
      />

      <PageContentBody>
        <FieldSet legend={translate('Metadata')}>
          <PageSectionContent
            error={error}
            errorMessage={translate('MetadataLoadError')}
            isFetching={isFetching}
            isPopulated={isFetched}
          >
            <div className={styles.metadatas}>
              {data.map((item) => (
                <MovieMetadataCard key={item.id} {...item} />
              ))}
            </div>
          </PageSectionContent>
        </FieldSet>

        <MovieMetadataOptions
          setChildSave={handleSetChildSave}
          onChildStateChange={handleChildStateChange}
        />
      </PageContentBody>
    </PageContent>
  );
}

export default MovieMetadataSettingsPage;
