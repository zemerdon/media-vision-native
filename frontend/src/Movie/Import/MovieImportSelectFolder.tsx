import React, { useCallback, useState } from 'react';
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
        <ImportExistingDatabasePanel
          manager="Radarr"
          onPress={openNativeBackup}
        />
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
