import React, { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import Alert from 'Components/Alert';
import FieldSet from 'Components/FieldSet';
import FileBrowserModal from 'Components/FileBrowser/FileBrowserModal';
import Icon from 'Components/Icon';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import InlineMarkdown from 'Components/Markdown/InlineMarkdown';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { icons, kinds, sizes } from 'Helpers/Props';
import RootFolders from 'RootFolder/RootFolders';
import useRootFolders, { useAddRootFolder } from 'RootFolder/useRootFolders';
import ImportExistingDatabasePanel from 'System/Backup/ImportExistingDatabasePanel';
import importPanelStyles from 'System/Backup/ImportExistingDatabasePanel.css';
import NativeBackupImportModal from 'System/Backup/NativeBackupImportModal';
import { useIsWindows } from 'System/Status/useSystemStatus';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import styles from './ImportSeriesSelectFolder.css';

function ImportSeriesSelectFolder() {
  const { isFetching, isFetched, error, data } = useRootFolders();
  const { addRootFolder, isAdding, addError } = useAddRootFolder();

  const isWindows = useIsWindows();

  const [isAddNewRootFolderModalOpen, setIsAddNewRootFolderModalOpen] =
    useState(false);
  const [isNativeBackupOpen, setIsNativeBackupOpen] = useState(false);
  const openNativeBackup = useCallback(() => setIsNativeBackupOpen(true), []);
  const closeNativeBackup = useCallback(() => setIsNativeBackupOpen(false), []);

  const wasAdding = usePrevious(isAdding);

  const hasRootFolders = data.length > 0;
  const goodFolderExample = isWindows ? 'C:\\tv shows' : '/tv shows';
  const badFolderExample = isWindows
    ? 'C:\\tv shows\\the simpsons'
    : '/tv shows/the simpsons';

  const handleAddNewRootFolderPress = useCallback(() => {
    setIsAddNewRootFolderModalOpen(true);
  }, []);

  const handleAddRootFolderModalClose = useCallback(() => {
    setIsAddNewRootFolderModalOpen(false);
  }, []);

  const handleNewRootFolderSelect = useCallback(
    ({ value }: InputChanged<string>) => {
      addRootFolder({ path: value });
    },
    [addRootFolder]
  );

  useEffect(() => {
    if (!isAdding && wasAdding && !addError) {
      data.reduce((acc, item) => {
        if (item.id > acc) {
          return item.id;
        }

        return acc;
      }, 0);
    }
  }, [isAdding, wasAdding, addError, data]);

  return (
    <PageContent title={translate('ImportSeries')}>
      <PageContentBody>
        <div className={styles.importActions}>
          <ImportExistingDatabasePanel
            manager="Sonarr"
            onPress={openNativeBackup}
          />
          <section
            className={importPanelStyles.panel}
            aria-label="TVDB to IMDb episode reconciliation"
          >
            <div className={importPanelStyles.copy}>
              <h2>TVDB → IMDb episode reconciliation</h2>
              <p>
                Resolve imported TVDB IDs using verified IMDb episode
                inventories. Scan, automatically match, review, exclude, retry
                and safely undo.
              </p>
            </div>
            <div className={importPanelStyles.actionRow}>
              <Link
                to="/add/import/reconcile"
                className={importPanelStyles.action}
              >
                Manage IMDb Titles
              </Link>
            </div>
          </section>
          <section
            className={importPanelStyles.panel}
            aria-label="TVDb Series title reconciliation"
          >
            <div className={importPanelStyles.copy}>
              <h2>TVDb title reconciliation</h2>
              <p>
                Review Series skipped during bulk IMDb to TVDb conversion.
                Confirm alternate titles once and retain the verified mapping
                across refreshes and future source changes.
              </p>
            </div>
            <div className={importPanelStyles.actionRow}>
              <Link
                to="/add/import/tvdb-titles"
                className={importPanelStyles.action}
              >
                Manage TVDb Titles
              </Link>
            </div>
          </section>
          <section
            className={importPanelStyles.panel}
            aria-label="IMDb episode air date fallback"
          >
            <div className={importPanelStyles.copy}>
              <h2>IMDb episode air dates</h2>
              <p>
                Fill missing dates with verified TVDb evidence while keeping
                IMDb identities and media files unchanged. Review uncertain
                matches individually and safely undo approvals.
              </p>
            </div>
            <div className={importPanelStyles.actionRow}>
              <Link
                to="/add/import/tvdb-airdates"
                className={importPanelStyles.action}
              >
                Manage TVDb Fallback
              </Link>
            </div>
          </section>
        </div>
        <div>
          <NativeBackupImportModal
            isOpen={isNativeBackupOpen}
            sourceManager="Sonarr"
            onModalClose={closeNativeBackup}
          />
        </div>
        {isFetching && !isFetched ? <LoadingIndicator /> : null}

        {!isFetching && error ? (
          <Alert kind={kinds.DANGER}>{translate('RootFoldersLoadError')}</Alert>
        ) : null}

        {!error && isFetched && (
          <div>
            <div className={styles.header}>
              {translate('LibraryImportSeriesHeader')}
            </div>

            <div className={styles.tips}>
              {translate('LibraryImportTips')}
              <ul>
                <li className={styles.tip}>
                  <InlineMarkdown
                    data={translate(
                      'LibraryImportTipsQualityInEpisodeFilename'
                    )}
                  />
                </li>
                <li className={styles.tip}>
                  <InlineMarkdown
                    data={translate('LibraryImportTipsSeriesUseRootFolder', {
                      goodFolderExample,
                      badFolderExample,
                    })}
                  />
                </li>
                <li className={styles.tip}>
                  {translate('LibraryImportTipsDontUseDownloadsFolder')}
                </li>
              </ul>
            </div>

            {hasRootFolders ? (
              <div className={styles.recentFolders}>
                <FieldSet legend={translate('RootFolders')}>
                  <RootFolders />
                </FieldSet>
              </div>
            ) : null}

            {!isAdding && addError ? (
              <Alert className={styles.addErrorAlert} kind={kinds.DANGER}>
                {translate('AddRootFolderError')}

                <ul>
                  {Array.isArray(addError.statusBody) ? (
                    addError.statusBody.map((e, index) => {
                      return <li key={index}>{e.errorMessage}</li>;
                    })
                  ) : (
                    <li>{JSON.stringify(addError.statusBody)}</li>
                  )}
                </ul>
              </Alert>
            ) : null}

            <div className={hasRootFolders ? undefined : styles.startImport}>
              <Button
                kind={kinds.PRIMARY}
                size={sizes.LARGE}
                onPress={handleAddNewRootFolderPress}
              >
                <Icon className={styles.importButtonIcon} name={icons.DRIVE} />
                {hasRootFolders
                  ? translate('ChooseAnotherFolder')
                  : translate('StartImport')}
              </Button>
            </div>

            <FileBrowserModal
              isOpen={isAddNewRootFolderModalOpen}
              name="rootFolderPath"
              value=""
              onChange={handleNewRootFolderSelect}
              onModalClose={handleAddRootFolderModalClose}
            />
          </div>
        )}
      </PageContentBody>
    </PageContent>
  );
}

export default ImportSeriesSelectFolder;
