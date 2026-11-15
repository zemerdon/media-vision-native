import React, { useCallback, useRef, useState } from 'react';
import Card from 'Components/Card';
import FieldSet from 'Components/FieldSet';
import Icon from 'Components/Icon';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageSectionContent from 'Components/Page/PageSectionContent';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import { icons } from 'Helpers/Props';
import MovieTagApiProvider from 'Movie/Tags/MovieTagApiProvider';
import styles from 'Settings/ImportLists/ImportLists/ImportLists.css';
import SettingsToolbar from 'Settings/SettingsToolbar';
import { SelectedSchema } from 'Settings/useProviderSchema';
import {
  SaveCallback,
  SettingsStateChange,
} from 'typings/Settings/SettingsState';
import translate from 'Utilities/String/translate';
import AddMovieImportListModal from './AddMovieImportListModal';
import EditMovieImportListModal from './EditMovieImportListModal';
import ManageMovieImportListsModal from './ManageMovieImportListsModal';
import MovieImportListCard from './MovieImportListCard';
import MovieImportListExclusions from './MovieImportListExclusions';
import MovieImportListOptions from './MovieImportListOptions';
import {
  useSortedMovieImportLists,
  useTestAllMovieImportLists,
} from './useMovieImportLists';

function MovieImportListSettingsPage() {
  const { isFetching, isFetched, data, error } = useSortedMovieImportLists();
  const { testAllMovieImportLists, isTestingAllMovieImportLists } =
    useTestAllMovieImportLists();

  const [isAddOpen, setIsAddOpen] = useState(false);
  const [selectedSchema, setSelectedSchema] = useState<
    SelectedSchema | undefined
  >();
  const [isNewEditOpen, setIsNewEditOpen] = useState(false);
  const [cloneId, setCloneId] = useState<number | undefined>();
  const [isManageOpen, setIsManageOpen] = useState(false);

  const saveOptions = useRef<() => void>();
  const [isSaving, setIsSaving] = useState(false);
  const [hasPendingChanges, setHasPendingChanges] = useState(false);

  const handleAddPress = useCallback(() => {
    setIsAddOpen(true);
  }, []);

  const handleAddClose = useCallback(() => {
    setIsAddOpen(false);
  }, []);

  const handleSelect = useCallback((schema: SelectedSchema) => {
    setSelectedSchema(schema);
    setIsAddOpen(false);
    setIsNewEditOpen(true);
  }, []);

  const handleNewEditClose = useCallback(() => {
    setSelectedSchema(undefined);
    setIsNewEditOpen(false);
  }, []);

  const handleTestAll = useCallback(() => {
    testAllMovieImportLists();
  }, [testAllMovieImportLists]);

  const handleClonePress = useCallback((id: number) => {
    setCloneId(id);
    setSelectedSchema(undefined);
    setIsNewEditOpen(true);
  }, []);

  const handleManagePress = useCallback(() => {
    setIsManageOpen(true);
  }, []);

  const handleManageClose = useCallback(() => {
    setIsManageOpen(false);
  }, []);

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

  const handleCloneEditClose = useCallback(() => {
    setCloneId(undefined);
    handleNewEditClose();
  }, [handleNewEditClose]);

  return (
    <MovieTagApiProvider>
      <PageContent title={translate('ImportListSettings')}>
        <SettingsToolbar
          isSaving={isSaving}
          hasPendingChanges={hasPendingChanges}
          additionalButtons={
            <>
              <PageToolbarSeparator />

              <PageToolbarButton
                label={translate('ManageLists')}
                iconName={icons.EDIT}
                onPress={handleManagePress}
              />

              <PageToolbarButton
                label={translate('TestAllLists')}
                iconName={icons.TEST}
                isSpinning={isTestingAllMovieImportLists}
                onPress={handleTestAll}
              />
            </>
          }
          onSavePress={handleSavePress}
        />

        <PageContentBody>
          <FieldSet legend={translate('ImportLists')}>
            <PageSectionContent
              errorMessage={translate('ImportListsLoadError')}
              error={error}
              isFetching={isFetching}
              isPopulated={isFetched}
            >
              <div className={styles.lists}>
                {data.map((item) => (
                  <MovieImportListCard
                    key={item.id}
                    {...item}
                    onClonePress={handleClonePress}
                  />
                ))}

                <Card
                  className={styles.addList}
                  aria-label={translate('AddImportList')}
                  onPress={handleAddPress}
                >
                  <div className={styles.center}>
                    <Icon name={icons.ADD} size={45} />
                  </div>
                </Card>
              </div>
            </PageSectionContent>
          </FieldSet>

          <MovieImportListOptions
            setChildSave={handleSetChildSave}
            onChildStateChange={handleChildStateChange}
          />

          <MovieImportListExclusions />

          <AddMovieImportListModal
            isOpen={isAddOpen}
            onSelect={handleSelect}
            onModalClose={handleAddClose}
          />

          {selectedSchema || cloneId ? (
            <EditMovieImportListModal
              selectedSchema={selectedSchema}
              cloneId={cloneId}
              isOpen={isNewEditOpen}
              onModalClose={handleCloneEditClose}
            />
          ) : null}

          <ManageMovieImportListsModal
            isOpen={isManageOpen}
            onModalClose={handleManageClose}
          />
        </PageContentBody>
      </PageContent>
    </MovieTagApiProvider>
  );
}

export default MovieImportListSettingsPage;
