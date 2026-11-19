import React, { useCallback, useState } from 'react';
import Card from 'Components/Card';
import FieldSet from 'Components/FieldSet';
import Icon from 'Components/Icon';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageSectionContent from 'Components/Page/PageSectionContent';
import { icons } from 'Helpers/Props';
import MovieTagApiProvider from 'Movie/Tags/MovieTagApiProvider';
import styles from 'Settings/Notifications/Notifications/Notifications.css';
import SettingsToolbar from 'Settings/SettingsToolbar';
import { SelectedSchema } from 'Settings/useProviderSchema';
import translate from 'Utilities/String/translate';
import AddMovieConnectionModal from './AddMovieConnectionModal';
import EditMovieConnectionModal from './EditMovieConnectionModal';
import MovieConnectionCard from './MovieConnectionCard';
import { useSortedMovieConnections } from './useMovieConnections';

function MovieConnectionSettingsPage() {
  const { isFetching, isFetched, data, error } = useSortedMovieConnections();
  const [isAddOpen, setIsAddOpen] = useState(false);
  const [selectedSchema, setSelectedSchema] = useState<
    SelectedSchema | undefined
  >();
  const [isNewEditOpen, setIsNewEditOpen] = useState(false);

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

  return (
    <MovieTagApiProvider>
      <PageContent title={translate('ConnectSettings')}>
        <SettingsToolbar showSave={false} />

        <PageContentBody>
          <FieldSet legend={translate('Connections')}>
            <PageSectionContent
              errorMessage={translate('ConnectionsLoadError')}
              error={error}
              isFetching={isFetching}
              isPopulated={isFetched}
            >
              <div className={styles.notifications}>
                {data.map((item) => (
                  <MovieConnectionCard key={item.id} {...item} />
                ))}

                <Card
                  className={styles.addNotification}
                  aria-label={translate('AddConnection')}
                  onPress={handleAddPress}
                >
                  <div className={styles.center}>
                    <Icon name={icons.ADD} size={45} />
                  </div>
                </Card>
              </div>

              <AddMovieConnectionModal
                isOpen={isAddOpen}
                onSelect={handleSelect}
                onModalClose={handleAddClose}
              />

              {selectedSchema ? (
                <EditMovieConnectionModal
                  selectedSchema={selectedSchema}
                  isOpen={isNewEditOpen}
                  onModalClose={handleNewEditClose}
                />
              ) : null}
            </PageSectionContent>
          </FieldSet>
        </PageContentBody>
      </PageContent>
    </MovieTagApiProvider>
  );
}

export default MovieConnectionSettingsPage;
