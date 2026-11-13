import { useQueryClient } from '@tanstack/react-query';
import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useAppValue } from 'App/appStore';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting, useExecuteCommand } from 'Commands/useCommands';
import Alert from 'Components/Alert';
import Form from 'Components/Form/Form';
import Icon from 'Components/Icon';
import Label from 'Components/Label';
import SpinnerButton from 'Components/Link/SpinnerButton';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import InlineMarkdown from 'Components/Markdown/InlineMarkdown';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { icons, kinds } from 'Helpers/Props';
import UpdateSettings from 'Settings/General/UpdateSettings';
import { useManageUpdateSettings } from 'Settings/General/useUpdateSettings';
import SettingsToolbar from 'Settings/SettingsToolbar';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import { useSystemStatusData } from 'System/Status/useSystemStatus';
import { InputChanged } from 'typings/inputs';
import formatDate from 'Utilities/Date/formatDate';
import formatDateTime from 'Utilities/Date/formatDateTime';
import translate from 'Utilities/String/translate';
import { getUpdateNotesText } from './updateNotes';
import UpdateReleaseNotes from './UpdateReleaseNotes';
import useUpdates from './useUpdates';
import styles from './Updates.css';

const VERSION_REGEX = /\d+\.\d+\.\d+\.\d+/i;

function Updates() {
  const queryClient = useQueryClient();
  const currentVersion = useAppValue('version');
  const { packageUpdateMechanism, packageUpdateMechanismMessage } =
    useSystemStatusData();

  const { shortDateFormat, longDateFormat, timeFormat } = useUiSettingsValues();
  const isInstallingUpdate = useCommandExecuting(
    CommandNames.ApplicationUpdate
  );

  const {
    data: updates,
    isFetched: isUpdatesFetched,
    isLoading: isLoadingUpdates,
    isFetching: isCheckingForUpdates,
    error: updatesError,
    refetch: refetchUpdates,
  } = useUpdates();
  const {
    settings: updateSettings,
    isFetched: isSettingsFetched,
    isFetching: isLoadingSettings,
    error: settingsError,
    updateSetting,
    saveSettings,
    isSaving,
    hasPendingChanges,
    validationErrors,
    validationWarnings,
  } = useManageUpdateSettings();

  const executeCommand = useExecuteCommand();
  const [isMajorUpdateModalOpen, setIsMajorUpdateModalOpen] = useState(false);
  const [createUpdateBackup, setCreateUpdateBackup] = useState(true);
  const isFetching = isLoadingUpdates || isLoadingSettings;
  const isPopulated = isUpdatesFetched && isSettingsFetched;
  const hasError = !!(updatesError || settingsError);
  const hasUpdates =
    isUpdatesFetched && isPopulated && !hasError && updates.length > 0;
  const noUpdates =
    isUpdatesFetched && isPopulated && !hasError && !updates.length;
  const wasInstallingUpdate = usePrevious(isInstallingUpdate);

  // A completed installation may change the running version. Invalidate
  // the in-memory release list; a remount/reload fetches fresh metadata.
  useEffect(() => {
    if (wasInstallingUpdate && !isInstallingUpdate) {
      queryClient
        .invalidateQueries({ queryKey: ['/update'] })
        .catch(() => undefined);
    }
  }, [wasInstallingUpdate, isInstallingUpdate, queryClient]);

  const externalUpdaterPrefix = translate('UpdateAppDirectlyLoadError');
  const externalUpdaterMessages: Record<string, string> = {
    external: translate('ExternalUpdater'),
    apt: translate('AptUpdater'),
    docker: translate('DockerUpdater'),
  };

  const { isMajorUpdate, hasUpdateToInstall } = useMemo(() => {
    const majorVersion = parseInt(
      currentVersion.match(VERSION_REGEX)?.[0] ?? '0'
    );

    const latestVersion = updates[0]?.version;
    const latestMajorVersion = parseInt(
      latestVersion?.match(VERSION_REGEX)?.[0] ?? '0'
    );

    return {
      isMajorUpdate: latestMajorVersion > majorVersion,
      hasUpdateToInstall: updates.some(
        (update) => update.installable && update.latest
      ),
    };
  }, [currentVersion, updates]);

  const noUpdateToInstall = hasUpdates && !hasUpdateToInstall;

  const handleCheckForUpdatesPress = useCallback(() => {
    // Re-query the existing GitHub-backed, manifest-validated update feed.
    // This deliberately does not execute ApplicationUpdate.
    refetchUpdates().catch(() => undefined);
  }, [refetchUpdates]);

  const handleInstallLatestPress = useCallback(() => {
    if (isMajorUpdate) {
      setIsMajorUpdateModalOpen(true);
    } else {
      executeCommand({
        name: CommandNames.ApplicationUpdate,
        createBackup: createUpdateBackup,
      });
    }
  }, [isMajorUpdate, setIsMajorUpdateModalOpen, executeCommand, createUpdateBackup]);

  const handleInstallLatestMajorVersionPress = useCallback(() => {
    setIsMajorUpdateModalOpen(false);

    executeCommand({
      name: CommandNames.ApplicationUpdate,
      installMajorUpdate: true,
      createBackup: createUpdateBackup,
    });
  }, [setIsMajorUpdateModalOpen, executeCommand, createUpdateBackup]);

  const handleCancelMajorVersionPress = useCallback(() => {
    setIsMajorUpdateModalOpen(false);
  }, [setIsMajorUpdateModalOpen]);

  const handleInputChange = useCallback(
    (change: InputChanged) => {
      // @ts-expect-error input change events aren't typed
      updateSetting(change.name, change.value);
    },
    [updateSetting]
  );

  return (
    <PageContent title={translate('Updates')}>
      <SettingsToolbar
        hasPendingChanges={hasPendingChanges}
        isSaving={isSaving}
        additionalButtons={
          <>
            <PageToolbarSeparator />
            <PageToolbarButton
              label={translate('CheckForUpdates')}
              iconName={icons.REFRESH}
              isSpinning={isCheckingForUpdates}
              isDisabled={
                !isSettingsFetched ||
                hasPendingChanges ||
                isSaving ||
                isInstallingUpdate
              }
              onPress={handleCheckForUpdatesPress}
            />
          </>
        }
        onSavePress={saveSettings}
      />

      <PageContentBody>
        {updateSettings && isSettingsFetched && !settingsError ? (
          <Form
            id="updateSettings"
            validationErrors={validationErrors}
            validationWarnings={validationWarnings}
          >
            <UpdateSettings
              branch={updateSettings.branch}
              updateAutomatically={updateSettings.updateAutomatically}
              onInputChange={handleInputChange}
            />
          </Form>
        ) : null}
        {!isUpdatesFetched && isLoadingUpdates && !hasError ? (
          <LoadingIndicator />
        ) : null}

        {noUpdates ? (
          <Alert kind={kinds.INFO}>{translate('NoUpdatesAreAvailable')}</Alert>
        ) : null}

        {hasUpdateToInstall ? (
          <div className={styles.messageContainer}>
            {packageUpdateMechanism === 'builtIn' ? (
              <div className={styles.installControls}>
                <SpinnerButton
                  kind={kinds.PRIMARY}
                  isSpinning={isInstallingUpdate}
                  onPress={handleInstallLatestPress}
                >
                  {translate('InstallLatest')}
                </SpinnerButton>
                <label className={styles.backupOption}>
                  <input
                    type="checkbox"
                    checked={createUpdateBackup}
                    disabled={isInstallingUpdate}
                    onChange={(event) =>
                      setCreateUpdateBackup(event.target.checked)
                    }
                  />
                  Create backup before updating
                </label>
                {!createUpdateBackup ? (
                  <span className={styles.backupWarning}>
                    No rollback database backup will be created for this update.
                  </span>
                ) : null}
              </div>
            ) : (
              <>
                <Icon name={icons.WARNING} kind={kinds.WARNING} size={30} />

                <div className={styles.message}>
                  {externalUpdaterPrefix}{' '}
                  <InlineMarkdown
                    data={
                      packageUpdateMechanismMessage ||
                      externalUpdaterMessages[packageUpdateMechanism] ||
                      externalUpdaterMessages.external
                    }
                  />
                </div>
              </>
            )}

            {isFetching ? (
              <LoadingIndicator className={styles.loading} size={20} />
            ) : null}
          </div>
        ) : null}

        {noUpdateToInstall && (
          <div className={styles.messageContainer}>
            <Icon
              className={styles.upToDateIcon}
              name={icons.CHECK_CIRCLE}
              size={30}
            />
            <div className={styles.message}>{translate('OnLatestVersion')}</div>

            {isFetching && (
              <LoadingIndicator className={styles.loading} size={20} />
            )}
          </div>
        )}

        {hasUpdates && (
          <div>
            {updates.slice(0, 1).map((update) => {
              const notes = getUpdateNotesText(update);

              return (
                <div key={update.version} className={styles.update}>
                  <div className={styles.info}>
                    <div className={styles.version}>{update.version}</div>
                    <div className={styles.space}>&mdash;</div>
                    <div
                      className={styles.date}
                      title={formatDateTime(
                        update.releaseDate,
                        longDateFormat,
                        timeFormat
                      )}
                    >
                      {formatDate(update.releaseDate, shortDateFormat)}
                    </div>

                    {update.branch === 'stable' ? null : (
                      <Label className={styles.label}>{update.branch}</Label>
                    )}

                    {update.version === currentVersion ? (
                      <Label
                        className={styles.label}
                        kind={kinds.SUCCESS}
                        title={formatDateTime(
                          update.installedOn,
                          longDateFormat,
                          timeFormat
                        )}
                      >
                        {translate('CurrentlyInstalled')}
                      </Label>
                    ) : null}

                    {update.version !== currentVersion && update.installedOn ? (
                      <Label
                        className={styles.label}
                        kind={kinds.INVERSE}
                        title={formatDateTime(
                          update.installedOn,
                          longDateFormat,
                          timeFormat
                        )}
                      >
                        {translate('PreviouslyInstalled')}
                      </Label>
                    ) : null}
                  </div>

                  <UpdateReleaseNotes notes={notes} />
                </div>
              );
            })}
          </div>
        )}

        {hasUpdates && updates.length > 1 ? (
          <details className={styles.changelogSection}>
            <summary>Changelog ({updates.length - 1} earlier releases)</summary>
            <p>
              Earlier release notes are for reference. The updater does not
              provide rollback or installation of those versions.
            </p>
            {updates.slice(1).map((update) => (
              <div key={update.version} className={styles.update}>
                <div className={styles.info}>
                  <div className={styles.version}>{update.version}</div>
                  <div className={styles.space}>&mdash;</div>
                  <div className={styles.date}>
                    {formatDate(update.releaseDate, shortDateFormat)}
                  </div>
                  {update.version === currentVersion ? (
                    <Label className={styles.label} kind={kinds.SUCCESS}>
                      {translate('CurrentlyInstalled')}
                    </Label>
                  ) : null}
                </div>
                <UpdateReleaseNotes notes={getUpdateNotesText(update)} />
              </div>
            ))}
          </details>
        ) : null}

        {updatesError ? (
          <Alert kind={kinds.WARNING}>
            {translate('FailedToFetchUpdates')}
          </Alert>
        ) : null}

        {settingsError ? (
          <Alert kind={kinds.DANGER}>
            {translate('FailedToFetchSettings')}
          </Alert>
        ) : null}

        <ConfirmModal
          isOpen={isMajorUpdateModalOpen}
          kind={kinds.WARNING}
          title={translate('InstallMajorVersionUpdate')}
          message={
            <div>
              <div>{translate('InstallMajorVersionUpdateMessage')}</div>
            </div>
          }
          confirmLabel={translate('Install')}
          onConfirm={handleInstallLatestMajorVersionPress}
          onCancel={handleCancelMajorVersionPress}
        />
      </PageContentBody>
    </PageContent>
  );
}

export default Updates;
