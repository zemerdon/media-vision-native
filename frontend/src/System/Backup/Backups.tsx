import React, { useCallback, useEffect, useState } from 'react';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting, useExecuteCommand } from 'Commands/useCommands';
import Alert from 'Components/Alert';
import Form from 'Components/Form/Form';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { icons, kinds } from 'Helpers/Props';
import BackupSettings from 'Settings/General/BackupSettings';
import SettingsToolbar from 'Settings/SettingsToolbar';
import formAlignment from 'System/Shared/OpticalFormAlignment.css';
import { InputChanged } from 'typings/inputs';
import fetchJson from 'Utilities/Fetch/fetchJson';
import getQueryPath from 'Utilities/Fetch/getQueryPath';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import BackupRow from './BackupRow';
import ComponentRecovery from './ComponentRecovery';
import RestoreBackupInline, { RestoreSource } from './RestoreBackupInline';
import useBackups from './useBackups';
import { useManageBackupSettings } from './useBackupSettings';
import recoveryStyles from './ComponentRecovery.css';

const columns: Column[] = [
  {
    name: 'type',
    label: '',
    isVisible: true,
  },
  {
    name: 'name',
    label: () => translate('Name'),
    isVisible: true,
  },
  {
    name: 'size',
    label: () => translate('Size'),
    isVisible: true,
  },
  {
    name: 'time',
    label: () => translate('Time'),
    isVisible: true,
  },
  {
    name: 'actions',
    label: '',
    isVisible: true,
  },
];

function Backups() {
  const executeCommand = useExecuteCommand();
  const {
    data: items,
    isLoading: isBackupsFetching,
    error: backupsError,
    refetch,
  } = useBackups();

  const {
    settings,
    isFetching: isSettingsFetching,
    isFetched: isSettingsFetched,
    error: settingsError,
    updateSetting,
    saveSettings,
    isSaving,
    hasPendingChanges,
    validationErrors,
    validationWarnings,
  } = useManageBackupSettings();

  const isBackupExecuting = useCommandExecuting(CommandNames.Backup);
  const [restoreSource, setRestoreSource] = useState<RestoreSource>('saved');
  const [restoreBackupId, setRestoreBackupId] = useState<number | null>(null);
  const [isLegacyRestoring, setIsLegacyRestoring] = useState(false);
  const [isClearAllOpen, setIsClearAllOpen] = useState(false);
  const [isClearingAll, setIsClearingAll] = useState(false);
  const [clearResult, setClearResult] = useState('');
  const [clearError, setClearError] = useState('');
  const wasBackupExecuting = usePrevious(isBackupExecuting);
  const hasBackups = !!items.length;
  const noBackups = !items.length && !isBackupsFetching && !backupsError;
  const managedBackups = items.filter(
    (item) =>
      item.name.toLowerCase().startsWith('media-vision_backup_v') &&
      item.name.toLowerCase().endsWith('.zip')
  );
  const managedSize = managedBackups.reduce(
    (total, item) => total + item.size,
    0
  );
  const canClearAll =
    managedBackups.length > 0 &&
    !isBackupExecuting &&
    !isLegacyRestoring &&
    !isClearingAll &&
    !isBackupsFetching;

  const handleBackupPress = useCallback(() => {
    executeCommand({
      name: CommandNames.Backup,
    });
  }, [executeCommand]);

  const handleClearAllPress = useCallback(() => {
    setClearError('');
    setIsClearAllOpen(true);
  }, []);
  const handleClearAllClose = useCallback(() => setIsClearAllOpen(false), []);
  const handleClearAllConfirm = useCallback(async () => {
    if (!canClearAll) return;
    setIsClearingAll(true);
    setClearError('');

    try {
      const result = await fetchJson<
        {
          deletedCount: number;
          reclaimedBytes: number;
          failedCount: number;
          failures: string[];
        },
        void
      >({
        method: 'DELETE',
        path: getQueryPath(
          `/system/backup/all?expectedCount=${managedBackups.length}&expectedSize=${managedSize}&confirmation=REMOVE%20ALL%20BACKUPS`,
          '/api/v5'
        ),
        headers: {
          'X-Api-Key': window.MediaVision.apiKey,
          'X-MediaVision-Client': 'MediaVision',
        },
      });
      setClearResult(
        `${result.deletedCount} owned backups deleted; ${formatBytes(
          result.reclaimedBytes
        )} reclaimed.${
          result.failedCount ? ` ${result.failedCount} deletion(s) failed.` : ''
        }`
      );
      setIsClearAllOpen(false);
      refetch();
    } catch {
      setClearError(
        'The backup list changed or deletion failed. Refresh the list and try again.'
      );
    } finally {
      setIsClearingAll(false);
    }
  }, [canClearAll, managedBackups.length, managedSize, refetch]);

  const focusRestoreOptions = useCallback(() => {
    const panel = document.getElementById('backup-restore-options');
    panel?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    panel?.focus({ preventScroll: true });
  }, []);

  const handleRestorePress = useCallback(() => {
    focusRestoreOptions();
  }, [focusRestoreOptions]);

  const handleRestoreSelected = useCallback(
    (id: number) => {
      setRestoreSource('saved');
      setRestoreBackupId(id);
      focusRestoreOptions();
    },
    [focusRestoreOptions]
  );

  const handleRestoreSourceChange = useCallback((source: RestoreSource) => {
    setRestoreSource(source);
  }, []);

  const handleInputChange = useCallback(
    (change: InputChanged) => {
      // @ts-expect-error input change events aren't typed
      updateSetting(change.name, change.value);
    },
    [updateSetting]
  );

  useEffect(() => {
    if (wasBackupExecuting && !isBackupExecuting) {
      refetch();
    }
  }, [isBackupExecuting, wasBackupExecuting, refetch]);

  // A clean installation has no server backups: show the upload path
  // immediately rather than leading with a disabled saved-backup picker.
  useEffect(() => {
    if (noBackups && restoreSource === 'saved') {
      setRestoreSource('upload');
    }
  }, [noBackups, restoreSource]);

  return (
    <PageContent title={translate('Backups')}>
      <SettingsToolbar
        hasPendingChanges={hasPendingChanges}
        isSaving={isSaving}
        additionalButtons={
          <>
            <PageToolbarSeparator />
            <PageToolbarButton
              label={translate('BackupNow')}
              iconName={icons.BACKUP}
              isSpinning={isBackupExecuting}
              onPress={handleBackupPress}
            />
            <PageToolbarButton
              label={translate('RestoreBackup')}
              iconName={icons.RESTORE}
              onPress={handleRestorePress}
            />
            <PageToolbarSeparator />
            <PageToolbarButton
              label="Remove All Backups"
              iconName={icons.REMOVE}
              isDisabled={!canClearAll}
              onPress={handleClearAllPress}
            />
          </>
        }
        onSavePress={saveSettings}
      />

      <PageContentBody>
        <ComponentRecovery />
        <div className={recoveryStyles.sectionTitle}>
          <h2>Older standard backups</h2>
          <p>
            For legacy Media Vision ZIPs. Portable recovery bundles above
            preserve additional Core data and are recommended for fresh
            installs.
          </p>
        </div>
        <RestoreBackupInline
          backups={items}
          source={restoreSource}
          selectedBackupId={restoreBackupId}
          onSourceChange={handleRestoreSourceChange}
          onSelectedBackupIdChange={setRestoreBackupId}
          onActivityChange={setIsLegacyRestoring}
        />
        {isSettingsFetching && !isSettingsFetched ? <LoadingIndicator /> : null}

        {!isSettingsFetching && settingsError ? (
          <Alert kind={kinds.DANGER}>
            {translate('BackupSettingsLoadError')}
          </Alert>
        ) : null}

        {settings && isSettingsFetched && !settingsError ? (
          <div className={recoveryStyles.sectionTitle}>
            <h2>Automatic backup settings</h2>
            <p>
              Choose where scheduled backups are stored and how long to keep
              them.
            </p>
          </div>
        ) : null}

        {settings && isSettingsFetched && !settingsError ? (
          <Form
            className={formAlignment.backup}
            id="backupSettings"
            validationErrors={validationErrors}
            validationWarnings={validationWarnings}
          >
            <BackupSettings
              backupFolder={settings.backupFolder}
              backupInterval={settings.backupInterval}
              backupRetention={settings.backupRetention}
              onInputChange={handleInputChange}
            />
          </Form>
        ) : null}

        <div className={recoveryStyles.sectionTitle}>
          <h2>Saved backups</h2>
          <p>
            Backups stored on Media Vision. You can also restore a ZIP from your
            computer above.
          </p>
        </div>
        {clearResult ? <Alert kind={kinds.INFO}>{clearResult}</Alert> : null}
        {clearError ? <Alert kind={kinds.DANGER}>{clearError}</Alert> : null}
        {isBackupsFetching ? <LoadingIndicator /> : null}

        {!isBackupsFetching && !!backupsError ? (
          <Alert kind={kinds.DANGER}>{translate('BackupsLoadError')}</Alert>
        ) : null}

        {noBackups ? (
          <Alert kind={kinds.INFO}>{translate('NoBackupsAreAvailable')}</Alert>
        ) : null}

        {hasBackups ? (
          <Table columns={columns}>
            <TableBody>
              {items.map((item) => {
                const { id, type, name, path, size, time } = item;

                return (
                  <BackupRow
                    key={id}
                    id={id}
                    type={type}
                    name={name}
                    path={path}
                    size={size}
                    time={time}
                    onRestorePress={handleRestoreSelected}
                  />
                );
              })}
            </TableBody>
          </Table>
        ) : null}
      </PageContentBody>

      <ConfirmModal
        isOpen={isClearAllOpen}
        kind={kinds.DANGER}
        title="Remove All Media Vision Backups?"
        message={`Permanently delete ${
          managedBackups.length
        } Media Vision-created backups, totaling ${formatBytes(
          managedSize
        )}? This cannot be undone. Unrelated ZIP files and older Sonarr backup archives will not be deleted.`}
        confirmLabel="Remove All Backups"
        onConfirm={handleClearAllConfirm}
        onCancel={handleClearAllClose}
      />
    </PageContent>
  );
}

export default Backups;
