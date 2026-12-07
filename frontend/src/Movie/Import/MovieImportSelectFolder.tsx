import React, { useCallback } from 'react';
import { useNavigate } from 'react-router-dom';
import styles from 'AddSeries/ImportSeries/SelectFolder/ImportSeriesSelectFolder.css';
import Alert from 'Components/Alert';
import FieldSet from 'Components/FieldSet';
import LibraryToolsBar from 'Components/LibraryToolsBar';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import { kinds } from 'Helpers/Props';
import { useMovieRootFolders } from 'Movie/RootFolder/useMovieRootFolders';
import AddMovieRootFolder from 'Settings/MediaManagement/MovieRootFolder/AddMovieRootFolder';
import ImportExistingDatabasePanel from 'System/Backup/ImportExistingDatabasePanel';
import importPanelStyles from 'System/Backup/ImportExistingDatabasePanel.css';
import translate from 'Utilities/String/translate';
import MovieImportRootFolders from './MovieImportRootFolders';

function MovieImportSelectFolder() {
  const { data, isFetching, isFetched, error } = useMovieRootFolders();
  const hasRootFolders = data.length > 0;
  const navigate = useNavigate();
  const openNativeBackup = useCallback(() => navigate('/movies/import/backup'), [navigate]);

  return (
    <PageContent title={translate('MovieLibraryImport')}>
      <PageContentBody>
        <div className={styles.importActions}>
          <ImportExistingDatabasePanel
            manager="Radarr"
            showAction={false}
            onPress={openNativeBackup}
          />
          <section
            className={importPanelStyles.panel}
            aria-label="Movie metadata title matching"
          >
            <div className={importPanelStyles.copy}>
              <h2>Movie metadata title matching</h2>
              <p>
                Review IMDb links for TMDb-managed Movies and TMDb artwork links
                for IMDb-managed Movies. Only independently verified IDs can be
                linked; metadata ownership, monitoring, profiles and media
                files are not changed.
              </p>
            </div>
          </section>
        </div>
        <LibraryToolsBar manager="movie" onImport={openNativeBackup} />
        {isFetching && !isFetched ? <LoadingIndicator /> : null}
        {!isFetching && error ? (
          <Alert kind={kinds.DANGER}>{translate('RootFoldersLoadError')}</Alert>
        ) : null}
        {isFetched && !error ? (
          <div>
            <div
              className={styles.header}
              role="heading"
              aria-level={1}
              data-mv-heading="page"
            >
              {translate('MovieLibraryImport')}
            </div>

            <Alert kind={kinds.INFO}>
              <strong>Recommended before importing:</strong> Run Folder / Filename
              Audit using Library Tools above to check whether movie folder
              titles and years agree with their filenames. Review any suggested
              corrections before importing to help improve matching. The audit
              is optional and scanning does not rename files or folders.
            </Alert>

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
