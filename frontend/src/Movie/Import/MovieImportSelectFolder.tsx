import React, { useCallback, useState } from 'react';
import { Link } from 'react-router-dom';
import styles from 'AddSeries/ImportSeries/SelectFolder/ImportSeriesSelectFolder.css';
import Alert from 'Components/Alert';
import FieldSet from 'Components/FieldSet';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import { kinds } from 'Helpers/Props';
import { useMovieRootFolders } from 'Movie/RootFolder/useMovieRootFolders';
import AddMovieRootFolder from 'Settings/MediaManagement/MovieRootFolder/AddMovieRootFolder';
import ImportExistingDatabasePanel from 'System/Backup/ImportExistingDatabasePanel';
import importPanelStyles from 'System/Backup/ImportExistingDatabasePanel.css';
import NativeBackupImportModal from 'System/Backup/NativeBackupImportModal';
import translate from 'Utilities/String/translate';
import MovieImportRootFolders from './MovieImportRootFolders';

function MovieImportSelectFolder() {
  const { data, isFetching, isFetched, error } = useMovieRootFolders();
  const hasRootFolders = data.length > 0;
  const [isNativeBackupOpen, setIsNativeBackupOpen] = useState(false);
  const openNativeBackup = useCallback(() => setIsNativeBackupOpen(true), []);
  const closeNativeBackup = useCallback(() => setIsNativeBackupOpen(false), []);

  return (
    <PageContent title={translate('MovieLibraryImport')}>
      <PageContentBody>
        <div className={styles.importActions}>
          <ImportExistingDatabasePanel
            manager="Radarr"
            onPress={openNativeBackup}
          />
          <section
            className={importPanelStyles.panel}
            aria-label="Movie artwork title matching"
          >
            <div className={importPanelStyles.copy}>
              <h2>Movie artwork title matching</h2>
              <p>
                Link IMDb-owned Movies to a verified TMDb ID for artwork without
                changing their metadata source, monitoring, profiles or media
                files.
              </p>
            </div>
            <div className={importPanelStyles.actionRow}>
              <Link
                className={importPanelStyles.action}
                to="/movies/titles/tmdb"
              >
                Manage TMDb Titles
              </Link>
            </div>
          </section>
        </div>
        <NativeBackupImportModal
          isOpen={isNativeBackupOpen}
          sourceManager="Radarr"
          onModalClose={closeNativeBackup}
        />
        {isFetching && !isFetched ? <LoadingIndicator /> : null}
        {!isFetching && error ? (
          <Alert kind={kinds.DANGER}>{translate('RootFoldersLoadError')}</Alert>
        ) : null}
        {isFetched && !error ? (
          <div>
            <div className={styles.header}>
              {translate('MovieLibraryImport')}
            </div>

            <div className={styles.tips}>
              {translate('LibraryImportTips')}
              <ul>
                <li className={styles.tip}>
                  {translate('MovieLibraryImportHelpText')}
                </li>
                <li className={styles.tip}>
                  {translate('LibraryImportTipsDontUseDownloadsFolder')}
                </li>
              </ul>
            </div>

            {hasRootFolders ? (
              <div className={styles.recentFolders}>
                <FieldSet legend={translate('RootFolders')}>
                  <MovieImportRootFolders />
                </FieldSet>
              </div>
            ) : null}

            <div className={hasRootFolders ? undefined : styles.startImport}>
              <AddMovieRootFolder />
            </div>
          </div>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default MovieImportSelectFolder;
