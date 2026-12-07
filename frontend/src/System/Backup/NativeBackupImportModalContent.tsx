/* eslint-disable react/jsx-no-bind -- Manager import form handlers preserve explicit preview and confirmation state. */
import React, { useCallback, useEffect, useState } from 'react';
import { useBlocker, useNavigate } from 'react-router-dom';
import { useAppValue } from 'App/appStore';
import Alert from 'Components/Alert';
import DescriptionList from 'Components/DescriptionList/DescriptionList';
import DescriptionListItemDescription from 'Components/DescriptionList/DescriptionListItemDescription';
import DescriptionListItemTitle from 'Components/DescriptionList/DescriptionListItemTitle';
import FieldSet from 'Components/FieldSet';
import TextInput from 'Components/Form/TextInput';
import Button from 'Components/Link/Button';
import 'Components/NeonAction.css';
import SpinnerButton from 'Components/Link/SpinnerButton';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { icons, kinds } from 'Helpers/Props';
import { useRestart } from 'System/useSystem';
import { FileInputChanged, InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import {
  createNativeBackupFormData,
  NativeBackupRootPathMapping,
  useImportNativeBackup,
  usePreviewNativeBackup,
} from './useNativeBackupImport';
import styles from './NativeBackupImportModalContent.css';

interface Props {
  sourceManager: 'Sonarr' | 'Radarr';
}

function rootPathMappingsEqual(
  left: readonly NativeBackupRootPathMapping[],
  right: readonly NativeBackupRootPathMapping[]
) {
  if (left.length !== right.length) {
    return false;
  }

  return left.every((mapping) => {
    const other = right.find(
      (candidate) => candidate.rootFolderId === mapping.rootFolderId
    );

    return (
      other?.sourcePath === mapping.sourcePath &&
      other.targetPath === mapping.targetPath
    );
  });
}

function getRequiredConfirmation(
  importMode: 'selective' | 'replace',
  sourceManager: 'Sonarr' | 'Radarr'
) {
  if (importMode === 'selective') {
    return sourceManager === 'Sonarr'
      ? 'IMPORT SERIES SETTINGS'
      : 'IMPORT MOVIES SETTINGS';
  }

  return sourceManager === 'Sonarr' ? 'OVERWRITE SERIES' : 'OVERWRITE MOVIES';
}

function NativeBackupImportPage({ sourceManager }: Props) {
  const navigate = useNavigate();
  const returnPath = sourceManager === 'Sonarr' ? '/add/import' : '/movies/import';
  const onModalClose = useCallback(() => navigate(returnPath), [navigate, returnPath]);
  const isRestarting = useAppValue('isRestarting');
  const { mutate: restart } = useRestart();
  const { previewBackup, preview, isPreviewing, previewError, resetPreview } =
    usePreviewNativeBackup();
  const {
    importBackup,
    result,
    isImporting,
    importError,
    importProgress,
    resetImport,
  } = useImportNativeBackup(sourceManager);

  const [path, setPath] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const [rootPathMappings, setRootPathMappings] = useState<
    NativeBackupRootPathMapping[]
  >([]);
  const [isReloading, setIsReloading] = useState(false);
  const [includeProviders, setIncludeProviders] = useState(false);
  const [includeConfiguration, setIncludeConfiguration] = useState(false);
  const [includeTags, setIncludeTags] = useState(false);
  const [importMode, setImportMode] = useState<'selective' | 'replace'>(
    'selective'
  );
  const [selectOverviewFilters, setSelectOverviewFilters] = useState(true);
  const [selectReleaseProfiles, setSelectReleaseProfiles] = useState(false);
  const [selectTagDefinitions, setSelectTagDefinitions] = useState(false);
  const [selectDelayProfiles, setSelectDelayProfiles] = useState(false);
  const [confirmed, setConfirmed] = useState(false);
  const [identityReviewed, setIdentityReviewed] = useState(false);
  const [overwriteConfirmation, setOverwriteConfirmation] = useState('');
  const requiredConfirmation = getRequiredConfirmation(
    importMode,
    sourceManager
  );
  const wasImporting = usePrevious(isImporting);
  const wasRestarting = usePrevious(isRestarting);

  const isBusy = isPreviewing || isImporting || isRestarting || isReloading;
  const blocker = useBlocker(isBusy);

  useEffect(() => {
    if (blocker.state === 'blocked') {
      blocker.reset();
    }
  }, [blocker]);

  useEffect(() => {
    if (!isBusy) {
      return;
    }

    const preventUnload = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = '';
    };
    window.addEventListener('beforeunload', preventUnload);
    return () => window.removeEventListener('beforeunload', preventUnload);
  }, [isBusy]);
  const mappingsMatchPreview = preview
    ? rootPathMappingsEqual(rootPathMappings, preview.rootFolders)
    : false;
  const hasValidFile = !!file && /\.(zip|db)$/i.test(file.name);
  const settingsSelected =
    importMode === 'replace' ||
    selectOverviewFilters ||
    selectReleaseProfiles ||
    selectTagDefinitions ||
    selectDelayProfiles;
  const canImport =
    hasValidFile &&
    settingsSelected &&
    !result &&
    !!preview?.canImport &&
    !!preview.sourceSha256 &&
    preview.source === sourceManager &&
    mappingsMatchPreview &&
    confirmed &&
    (importMode === 'selective' ||
      !preview.identitySummary?.reviewCount ||
      identityReviewed) &&
    overwriteConfirmation === requiredConfirmation &&
    !isBusy;

  const missingRequirements = [
    ...(!hasValidFile
      ? ['Choose a valid Sonarr/Radarr backup ZIP or SQLite database.']
      : []),
    ...(!settingsSelected ? ['Select at least one safe import category.'] : []),
    ...(!preview && hasValidFile && settingsSelected
      ? ['Finish backup validation and preview.']
      : []),
    ...(preview && !preview.canImport ? preview.blockingReasons : []),
    ...(preview && preview.source !== sourceManager
      ? [`Choose the correct ${sourceManager} source backup.`]
      : []),
    ...(preview && !preview.sourceSha256
      ? ['Revalidate the backup fingerprint.']
      : []),
    ...(preview && !mappingsMatchPreview
      ? ['Review and confirm required root folder mappings.']
      : []),
    ...(!confirmed ? ['Approve the reviewed import changes.'] : []),
    ...(importMode === 'replace' &&
    preview?.identitySummary?.reviewCount &&
    !identityReviewed
      ? ['Review unresolved library identities.']
      : []),
    ...(overwriteConfirmation !== requiredConfirmation
      ? [`Enter the exact confirmation phrase: ${requiredConfirmation}`]
      : []),
    ...(isBusy ? ['Finish the current operation before importing.'] : []),
    ...(result ? ['This import has already completed.'] : []),
  ];
  const disabledExplanation = missingRequirements.join(' ');

  const handlePathChange = useCallback(
    ({ value, files }: FileInputChanged) => {
      setPath(value);
      setFile(files?.length ? files[0] : null);
      setRootPathMappings([]);
      setConfirmed(false);
      setIdentityReviewed(false);
      setOverwriteConfirmation('');
      resetPreview();
      resetImport();
    },
    [resetImport, resetPreview]
  );

  const handleRootPathChange = useCallback(
    ({ name, value }: InputChanged<string>) => {
      const rootFolderId = Number.parseInt(name.slice('rootPath-'.length));

      setConfirmed(false);
      setIdentityReviewed(false);
      setOverwriteConfirmation('');
      const updatedMappings = rootPathMappings.map((mapping) =>
        mapping.rootFolderId === rootFolderId
          ? { ...mapping, targetPath: value }
          : mapping
      );

      setRootPathMappings(updatedMappings);
      resetPreview();
      resetImport();

      if (file && /\.(zip|db)$/i.test(file.name)) {
        previewBackup(
          createNativeBackupFormData(
            file,
            updatedMappings,
            sourceManager,
            includeProviders,
            includeConfiguration,
            undefined,
            false,
            undefined,
            false,
            includeTags || includeProviders,
            importMode,
            selectOverviewFilters,
            selectReleaseProfiles,
            selectTagDefinitions,
            selectDelayProfiles
          )
        );
      }
    },
    [
      file,
      rootPathMappings,
      sourceManager,
      includeProviders,
      includeConfiguration,
      includeTags,
      importMode,
      selectOverviewFilters,
      selectReleaseProfiles,
      selectTagDefinitions,
      selectDelayProfiles,
      previewBackup,
      resetPreview,
      resetImport,
    ]
  );

  // Choosing a backup file, import mode, or selected section automatically
  // requests a fresh preview. The previous preview is reset by the controls.
  // Do not depend on rootPathMappings: applying the returned mappings would
  // otherwise create a preview feedback loop.
  useEffect(() => {
    if (
      file &&
      /\.(zip|db)$/i.test(file.name) &&
      settingsSelected &&
      !result &&
      !isImporting &&
      !isRestarting &&
      !isReloading
    ) {
      previewBackup(
        createNativeBackupFormData(
          file,
          [],
          sourceManager,
          includeProviders,
          includeConfiguration,
          undefined,
          false,
          undefined,
          false,
          includeTags || includeProviders,
          importMode,
          selectOverviewFilters,
          selectReleaseProfiles,
          selectTagDefinitions,
          selectDelayProfiles
        )
      );
    }
  }, [
    file,
    sourceManager,
    includeProviders,
    includeConfiguration,
    includeTags,
    importMode,
    selectOverviewFilters,
    selectReleaseProfiles,
    selectTagDefinitions,
    selectDelayProfiles,
    settingsSelected,
    result,
    isImporting,
    isRestarting,
    isReloading,
    previewBackup,
  ]);

  const handleSelectAllSafe = useCallback(() => {
    setSelectOverviewFilters(true);
    setSelectReleaseProfiles(true);
    setSelectTagDefinitions(true);
    setSelectDelayProfiles(true);
    setConfirmed(false);
    setIdentityReviewed(false);
    setOverwriteConfirmation('');
    resetPreview();
    resetImport();
  }, [resetPreview, resetImport]);

  const handleClearCategories = useCallback(() => {
    setSelectOverviewFilters(false);
    setSelectReleaseProfiles(false);
    setSelectTagDefinitions(false);
    setSelectDelayProfiles(false);
    setConfirmed(false);
    setIdentityReviewed(false);
    setOverwriteConfirmation('');
    resetPreview();
    resetImport();
  }, [resetPreview, resetImport]);

  const handleTagsChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      setIncludeTags(event.target.checked);
      setConfirmed(false);
      setIdentityReviewed(false);
      setOverwriteConfirmation('');
      resetPreview();
      resetImport();
    },
    [resetPreview, resetImport]
  );

  const handleIdentityReviewChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      setIdentityReviewed(event.target.checked);
    },
    []
  );

  const handleImportPress = useCallback(() => {
    if (
      file &&
      preview?.canImport &&
      preview.sourceSha256 &&
      mappingsMatchPreview &&
      confirmed &&
      (importMode === 'selective' ||
        !preview.identitySummary?.reviewCount ||
        identityReviewed) &&
      overwriteConfirmation === requiredConfirmation
    ) {
      importBackup(
        createNativeBackupFormData(
          file,
          preview.rootFolders,
          sourceManager,
          includeProviders,
          includeConfiguration,
          preview.sourceSha256,
          true,
          overwriteConfirmation,
          identityReviewed,
          includeTags || includeProviders,
          importMode,
          selectOverviewFilters,
          selectReleaseProfiles,
          selectTagDefinitions,
          selectDelayProfiles
        )
      );
    }
  }, [
    file,
    importBackup,
    mappingsMatchPreview,
    preview,
    sourceManager,
    includeProviders,
    includeConfiguration,
    confirmed,
    identityReviewed,
    overwriteConfirmation,
    requiredConfirmation,
    includeTags,
    importMode,
    selectOverviewFilters,
    selectReleaseProfiles,
    selectTagDefinitions,
    selectDelayProfiles,
  ]);

  useEffect(() => {
    if (preview) {
      setRootPathMappings(preview.rootFolders);
    }
  }, [preview]);

  useEffect(() => {
    if (
      wasImporting &&
      !isImporting &&
      !importError &&
      result?.restartRequired
    ) {
      restart();
    }
  }, [importError, isImporting, restart, result, wasImporting]);

  useEffect(() => {
    if (wasRestarting && !isRestarting) {
      setIsReloading(true);
      window.location.reload();
    }
  }, [isRestarting, wasRestarting]);

  return (
    <PageContent title={'Import ' + sourceManager + ' backup ZIP'}>
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarButton
            label="Back"
            iconName={icons.ARROW_LEFT}
            isDisabled={isBusy}
            onPress={onModalClose}
          />
        </PageToolbarSection>
      </PageToolbar>
      <PageContentBody>
        <h2>Import {sourceManager} backup ZIP</h2>
        <Alert kind={kinds.INFO}>
          Upload a {sourceManager} backup ZIP downloaded from System → Backup
          (or its extracted SQLite .db file). Media Vision identifies the
          included application database and validates its contents. The source
          database is never modified. Choose only the settings you need to
          import without replacing your existing library, or explicitly select
          full manager replacement. A Media Vision backup is created before
          either operation. The other manager and actual media files remain
          untouched.
        </Alert>

        <FieldSet legend="Step 1 — Select source backup ZIP">
          <TextInput
            className={styles.backupFileInput}
            type="file"
            name="path"
            value={path}
            onChange={handlePathChange}
          />
          <p>
            Source: {sourceManager}; destination:{' '}
            {sourceManager === 'Sonarr' ? 'Series' : 'Movies'} only. A ZIP is
            preferred; an extracted .db is also accepted.
          </p>
        </FieldSet>

        <FieldSet legend="Step 2 — Choose what to import">
          <label className={styles.optionRow}>
            <input
              className={styles.checkbox}
              type="radio"
              name="nativeBackupMode"
              checked={importMode === 'selective'}
              onChange={() => {
                setImportMode('selective');
                setConfirmed(false);
                setIdentityReviewed(false);
                setOverwriteConfirmation('');
                resetPreview();
                resetImport();
              }}
            />{' '}
            <strong>Import selected categories</strong> — safely add supported
            items without replacing existing library records.
          </label>
          <label className={styles.optionRow}>
            <input
              className={styles.checkbox}
              type="radio"
              name="nativeBackupMode"
              checked={importMode === 'replace'}
              onChange={() => {
                setImportMode('replace');
                setConfirmed(false);
                setIdentityReviewed(false);
                setOverwriteConfirmation('');
                resetPreview();
                resetImport();
              }}
            />{' '}
            <strong>Replace manager library database</strong> — destructive,
            requires explicit confirmation.
          </label>

          {importMode === 'selective' ? (
            <>
              <p>
                Import supported settings without overwriting your library.
                Entries with the same name are left untouched.
              </p>
              <label className={styles.optionRow}>
                <input
                  className={styles.checkbox}
                  type="checkbox"
                  checked={selectOverviewFilters}
                  onChange={(event) => {
                    setSelectOverviewFilters(event.target.checked);
                    setConfirmed(false);
                    setOverwriteConfirmation('');
                    resetPreview();
                    resetImport();
                  }}
                />{' '}
                <strong>Overview filters</strong> — selected Series or Movies
                filters from the backup.
              </label>
              <label className={styles.optionRow}>
                <input
                  className={styles.checkbox}
                  type="checkbox"
                  checked={selectReleaseProfiles}
                  onChange={(event) => {
                    setSelectReleaseProfiles(event.target.checked);
                    setConfirmed(false);
                    setOverwriteConfirmation('');
                    resetPreview();
                    resetImport();
                  }}
                />{' '}
                <strong>Release profiles</strong> — keep valid required and
                ignored words; reset source indexer and tag links.
              </label>
              <label className={styles.optionRow}>
                <input
                  className={styles.checkbox}
                  type="checkbox"
                  checked={selectTagDefinitions}
                  onChange={(event) => {
                    setSelectTagDefinitions(event.target.checked);
                    setConfirmed(false);
                    setOverwriteConfirmation('');
                    resetPreview();
                    resetImport();
                  }}
                />{' '}
                <strong>Tag definitions</strong> — add only new labels with
                independent destination IDs; never change existing tag links.
              </label>
              <label className={styles.optionRow}>
                <input
                  className={styles.checkbox}
                  type="checkbox"
                  checked={selectDelayProfiles}
                  onChange={(event) => {
                    setSelectDelayProfiles(event.target.checked);
                    setConfirmed(false);
                    setOverwriteConfirmation('');
                    resetPreview();
                    resetImport();
                  }}
                />{' '}
                <strong>Safe delay profiles</strong> — add compatible untagged
                policies only. Tagged, unsupported, duplicate or unsafe policies
                are skipped and reported; review destination delay ordering
                after import.
              </label>
              <div className={styles.categoryActions}>
                <button
                  type="button"
                  className="mv-neon-action"
                  onClick={handleSelectAllSafe}
                >
                  Select all safe categories
                </button>
                <button
                  type="button"
                  className="mv-neon-action"
                  onClick={handleClearCategories}
                >
                  Clear selections
                </button>
              </div>
              <p className={styles.compactHint}>
                Linked library, root, quality and provider records are only
                supported through explicit manager replacement, not the safe
                additive settings import. No unrelated manager or media files
                are changed.
              </p>
              {!settingsSelected ? (
                <Alert kind={kinds.WARNING}>
                  Select at least one section to preview and import.
                </Alert>
              ) : null}
            </>
          ) : (
            <>
              <Alert kind={kinds.DANGER}>
                Full replacement removes this manager's existing library and
                linked records. It is not a safe additive database merge. Use
                individual category import above if you already have a library.
              </Alert>
              <button
                type="button"
                className={`${styles.databaseOnlyPreset} mv-neon-action`}
                onClick={() => {
                  setIncludeProviders(false);
                  setIncludeConfiguration(false);
                  setIncludeTags(false);
                  setConfirmed(false);
                  setIdentityReviewed(false);
                  setOverwriteConfirmation('');
                  resetPreview();
                  resetImport();
                }}
              >
                Database only — exclude optional providers and settings
              </button>
              <label>
                <input
                  type="checkbox"
                  checked={true}
                  disabled={true}
                  readOnly={true}
                />{' '}
                Library titles, original identifiers and monitoring
              </label>
              <div>
                <label>
                  <input
                    type="checkbox"
                    checked={true}
                    disabled={true}
                    readOnly={true}
                  />{' '}
                  Root folders and registered files
                </label>
              </div>
              <div>
                <label>
                  <input
                    type="checkbox"
                    checked={true}
                    disabled={true}
                    readOnly={true}
                  />{' '}
                  Quality profiles, quality definitions and custom formats
                </label>
              </div>
              <p>
                These categories are linked by IDs and must be transferred
                together. This is a manager-scoped replacement, not a merge.
                Browser-local filters and unsupported sections cannot be
                selected.
              </p>
              <div>
                <label>
                  <input
                    type="checkbox"
                    checked={includeTags || includeProviders}
                    disabled={includeProviders}
                    onChange={handleTagsChange}
                  />{' '}
                  Include source tags and supported tag-based filter
                  associations
                  {includeProviders ? ' (required with provider import)' : ''}
                </label>
              </div>
              <label>
                <input
                  type="checkbox"
                  checked={includeProviders}
                  onChange={(event) => {
                    setIncludeProviders(event.target.checked);
                    setConfirmed(false);
                    setIdentityReviewed(false);
                    setOverwriteConfirmation('');
                    resetPreview();
                  }}
                />{' '}
                Include indexers, download clients, notifications and stored
                provider credentials
              </label>
              <div>
                <label>
                  <input
                    type="checkbox"
                    checked={includeConfiguration}
                    onChange={(event) => {
                      setIncludeConfiguration(event.target.checked);
                      setConfirmed(false);
                      setIdentityReviewed(false);
                      resetPreview();
                    }}
                  />{' '}
                  Include supported naming, scheduling and other manager
                  settings
                </label>
              </div>
            </>
          )}
        </FieldSet>

        {previewError ? (
          <Alert kind={kinds.DANGER}>{previewError.message}</Alert>
        ) : null}
        {isPreviewing ? (
          <Alert kind={kinds.INFO}>
            Previewing selected backup and sections…
          </Alert>
        ) : null}

        {importProgress &&
        (importProgress.state === 'running' ||
          importProgress.state === 'queued') ? (
          <Alert kind={kinds.INFO}>
            Native import job {importProgress.state}: {importProgress.phase}
            {importProgress.percent !== null
              ? ` — approximately ${importProgress.percent}%`
              : ''}
            . The server continues importing even if this page is closed.
            Reopening this wizard will recover the job status.
          </Alert>
        ) : null}
        {importError ? (
          <Alert kind={kinds.DANGER}>{importError.message}</Alert>
        ) : null}

        {result && !result.restartRequired && !importError ? (
          <Alert kind={kinds.SUCCESS}>
            Settings imported: {result.importedItems} new record(s).
            {result.skippedItems
              ? ` ${result.skippedItems} already existing or invalid record(s) skipped.`
              : ''}
            Your library has not been replaced.
          </Alert>
        ) : null}

        {preview ? (
          <>
            {preview.source !== sourceManager ? (
              <Alert kind={kinds.DANGER}>
                This database belongs to {preview.source}; only {sourceManager}{' '}
                imports are allowed here.
              </Alert>
            ) : null}
            {preview.overwriteTarget ? (
              <Alert kind={kinds.WARNING}>
                REPLACEMENT: {preview.existingTargetRecords} existing rows in
                this manager's library/profile/dependent tables will be
                replaced, not merged. Other manager data is untouched.
              </Alert>
            ) : null}
            <FieldSet legend={`Step 3 — ${translate('NativeBackupPreview')}`}>
              <DescriptionList>
                <DescriptionListItemTitle>
                  {translate('Source')}
                </DescriptionListItemTitle>
                <DescriptionListItemDescription>
                  {preview.source}
                </DescriptionListItemDescription>

                <DescriptionListItemTitle>
                  {translate('NativeBackupTargetManager')}
                </DescriptionListItemTitle>
                <DescriptionListItemDescription>
                  {preview.target}
                </DescriptionListItemDescription>

                <DescriptionListItemTitle>
                  {translate('Version')}
                </DescriptionListItemTitle>
                <DescriptionListItemDescription>
                  {preview.sourceVersion || translate('Unknown')}
                </DescriptionListItemDescription>

                <DescriptionListItemTitle>
                  {translate('NativeBackupMigrationVersion')}
                </DescriptionListItemTitle>
                <DescriptionListItemDescription>
                  {preview.sourceMigrationVersion}
                </DescriptionListItemDescription>
              </DescriptionList>
            </FieldSet>

            {importMode === 'replace' && preview.identitySummary ? (
              <FieldSet legend="Source identity review (read-only)">
                <Alert
                  kind={
                    preview.identitySummary.reviewCount
                      ? kinds.WARNING
                      : kinds.INFO
                  }
                >
                  {preview.identitySummary.imdbPresent} of{' '}
                  {preview.identitySummary.total}{' '}
                  {sourceManager === 'Sonarr' ? 'series' : 'movies'} have an
                  IMDb ID. {preview.identitySummary.reviewCount} source records
                  need identity review. IDs are copied from this backup as-is;
                  they are not re-identified by title search or by the other
                  manager.
                </Alert>
                <DescriptionList>
                  {[
                    ['Missing IMDb ID', preview.identitySummary.imdbMissing],
                    ['Malformed IMDb ID', preview.identitySummary.imdbInvalid],
                    ['Repeated IMDb ID', preview.identitySummary.duplicateImdb],
                    [
                      'Repeated primary provider ID',
                      preview.identitySummary.duplicateProvider,
                    ],
                    [
                      'Folder / metadata year mismatch',
                      preview.identitySummary.folderYearConflict,
                    ],
                  ].map(([label, count]) => (
                    <React.Fragment key={label}>
                      <DescriptionListItemTitle>
                        {label}
                      </DescriptionListItemTitle>
                      <DescriptionListItemDescription>
                        {count}
                      </DescriptionListItemDescription>
                    </React.Fragment>
                  ))}
                </DescriptionList>
                {preview.identitySummary.folderYearConflict > 0 ? (
                  <details>
                    <summary>
                      Review {preview.identitySummary.folderYearWarnings.length}{' '}
                      of {preview.identitySummary.folderYearConflict}{' '}
                      folder-year warnings (diagnostic only)
                    </summary>
                    <p>
                      Folder years are never used to replace the trusted TMDb
                      identity during migration.
                    </p>
                    <ul>
                      {preview.identitySummary.folderYearWarnings.map(
                        (item, index) => (
                          <li key={index}>
                            <strong>{item.title}</strong> (TMDb{' '}
                            {item.providerId}): folder {item.folderYear},
                            metadata {item.metadataYear}
                          </li>
                        )
                      )}
                    </ul>
                  </details>
                ) : null}
                {preview.identitySummary.reviewItems.length ? (
                  <details>
                    <summary>
                      Inspect {preview.identitySummary.reviewItems.length} of{' '}
                      {preview.identitySummary.reviewCount} flagged records
                    </summary>
                    <ul>
                      {preview.identitySummary.reviewItems.map(
                        (item, index) => (
                          <li key={index}>
                            <strong>{item.title}</strong> (
                            {item.imdbId || 'IMDb missing'},{' '}
                            {sourceManager === 'Sonarr' ? 'TVDB' : 'TMDB'}{' '}
                            {item.providerId || 'missing'}): {item.reason}
                          </li>
                        )
                      )}
                    </ul>
                  </details>
                ) : null}
                {preview.identitySummary.reviewCount > 0 &&
                preview.canImport &&
                preview.source === sourceManager ? (
                  <label>
                    <input
                      type="checkbox"
                      checked={identityReviewed}
                      onChange={handleIdentityReviewChange}
                    />{' '}
                    I have reviewed the flagged backup identities. I understand
                    that imported IDs are preserved and any conflicts need
                    separate manual correction after import.
                  </label>
                ) : null}
              </FieldSet>
            ) : null}

            {rootPathMappings.length ? (
              <FieldSet legend={translate('NativeBackupRootPathMappings')}>
                <Alert kind={kinds.INFO}>
                  {translate('NativeBackupRootPathMappingsHelpText')}
                </Alert>

                <DescriptionList>
                  {rootPathMappings.map((mapping) => {
                    const reviewedMapping = preview.rootFolders.find(
                      (candidate) =>
                        candidate.rootFolderId === mapping.rootFolderId
                    );
                    const isReviewed =
                      reviewedMapping?.sourcePath === mapping.sourcePath &&
                      reviewedMapping.targetPath === mapping.targetPath;

                    return (
                      <React.Fragment key={mapping.rootFolderId}>
                        <DescriptionListItemTitle>
                          {mapping.sourcePath}
                        </DescriptionListItemTitle>
                        <DescriptionListItemDescription>
                          <TextInput
                            name={`rootPath-${mapping.rootFolderId}`}
                            value={mapping.targetPath}
                            onChange={handleRootPathChange}
                          />

                          {isReviewed ? (
                            <div>
                              {mapping.targetPathExists
                                ? translate('NativeBackupTargetPathAccessible')
                                : translate(
                                    'NativeBackupTargetPathNotAccessible'
                                  )}
                            </div>
                          ) : null}
                        </DescriptionListItemDescription>
                      </React.Fragment>
                    );
                  })}
                </DescriptionList>
              </FieldSet>
            ) : null}

            {mappingsMatchPreview ? null : (
              <Alert kind={kinds.WARNING}>
                {translate('NativeBackupRootPathMappingsChanged')}
              </Alert>
            )}

            <FieldSet legend={translate('NativeBackupImportSections')}>
              <DescriptionList>
                {preview.sections.map((section) => (
                  <React.Fragment key={section.name}>
                    <DescriptionListItemTitle>
                      {section.name}
                    </DescriptionListItemTitle>
                    <DescriptionListItemDescription>
                      {section.sourceCount}{' '}
                      {section.supported
                        ? translate('NativeBackupWillImport')
                        : translate('NativeBackupWillNotImport')}
                      {section.note ? ` — ${section.note}` : ''}
                    </DescriptionListItemDescription>
                  </React.Fragment>
                ))}
              </DescriptionList>
            </FieldSet>

            {preview.blockingReasons.map((reason) => (
              <Alert key={reason} kind={kinds.DANGER}>
                {reason}
              </Alert>
            ))}

            {preview.canImport &&
            preview.source === sourceManager &&
            mappingsMatchPreview ? (
              <label
                className={
                  importMode === 'replace'
                    ? styles.dangerConfirmation
                    : styles.confirmation
                }
              >
                <input
                  className={styles.checkbox}
                  type="checkbox"
                  checked={confirmed}
                  onChange={(event) => setConfirmed(event.target.checked)}
                />{' '}
                {importMode === 'selective'
                  ? 'I approve importing only the selected settings, preserving my existing library.'
                  : 'I authorize replacing this manager library and profiles after a Media Vision backup. Existing title IDs and histories will be lost.'}
              </label>
            ) : null}

            {preview.canImport &&
            preview.source === sourceManager &&
            mappingsMatchPreview ? (
              <div>
                <p>
                  Type <strong>{requiredConfirmation}</strong> to approve
                  {importMode === 'replace'
                    ? ' library replacement:'
                    : ' selected settings import:'}
                </p>
                <TextInput
                  className={styles.redConfirmationField}
                  name="overwriteConfirmation"
                  value={overwriteConfirmation}
                  onChange={({ value }: InputChanged<string>) =>
                    setOverwriteConfirmation(value)
                  }
                />
              </div>
            ) : null}

            {preview.warnings.map((warning) => (
              <Alert key={warning} kind={kinds.WARNING}>
                {warning}
              </Alert>
            ))}
          </>
        ) : null}
      <div className={styles.wizardFooter}>
        <div className={styles.footerCancel}>
          <Button
            className="mv-neon-action"
            isDisabled={isBusy}
            onPress={onModalClose}
          >
            {translate('Cancel')}
          </Button>
        </div>
        <div className={styles.footerActions}>
          <span
            tabIndex={!canImport ? 0 : -1}
            title={!canImport ? disabledExplanation : undefined}
            aria-label={!canImport ? disabledExplanation : undefined}
            className={styles.disabledActionWrapper}
          >
            <SpinnerButton
              kind={importMode === 'replace' ? kinds.DANGER : kinds.PRIMARY}
              className={
                importMode === 'selective'
                  ? 'mv-neon-action mv-neon-primary'
                  : undefined
              }
              isDisabled={!canImport}
              isSpinning={isImporting || isRestarting || isReloading}
              onPress={handleImportPress}
            >
              {importMode === 'selective'
                ? `Import ${sourceManager} settings`
                : `Replace ${sourceManager} library`}
            </SpinnerButton>
          </span>
          {!canImport && !isBusy ? (
            <span className={styles.requirementsHelp} role="status">
              <strong>Before importing:</strong> {disabledExplanation}
            </span>
          ) : null}
        </div>
      </div>
      </PageContentBody>
    </PageContent>
  );
}

export default NativeBackupImportPage;
