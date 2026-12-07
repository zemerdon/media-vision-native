/* eslint-disable no-nested-ternary, react/jsx-no-bind, prefer-template -- Legacy installer update UI uses scoped handlers and nested status labels. */
import { useQueryClient } from '@tanstack/react-query';
import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useAppValue } from 'App/appStore';
import CommandNames from 'Commands/CommandNames';
import {
  useCommand,
  useCommandExecuting,
  useExecuteCommand,
} from 'Commands/useCommands';
import SpinnerButton from 'Components/Link/SpinnerButton';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import InlineMarkdown from 'Components/Markdown/InlineMarkdown';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { kinds } from 'Helpers/Props';
import { useManageUpdateSettings } from 'Settings/General/useUpdateSettings';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import { useSystemStatusData } from 'System/Status/useSystemStatus';
import formatDate from 'Utilities/Date/formatDate';
import formatDateTime from 'Utilities/Date/formatDateTime';
import formatAppVersion from 'Utilities/String/formatAppVersion';
import translate from 'Utilities/String/translate';
import ComponentChangelog from './ComponentChangelog';
import { getCoreChangelogReleases } from './coreChangelog';
import MvApiComponents, { type ComponentHistories } from './MvApiComponents';
import {
  isTerminalUpdate,
  updateProgressDetails,
  useNativeUpdateProgress,
} from './nativeUpdateProgress';
import {
  clearCoreUpdatePending,
  CORE_UPDATE_STARTED_EVENT,
  markCoreUpdatePending,
  readCoreUpdatePending,
} from './postUpdateRefresh';
import useUpdates from './useUpdates';
import styles from './Updates.css';

const VERSION_REGEX = /\d+\.\d+\.\d+\.\d+/i;

function Updates() {
  const queryClient = useQueryClient();
  const currentVersion = useAppValue('version');
  const updateCommand = useCommand(CommandNames.ApplicationUpdate);
  const [pendingCoreUpdate, setPendingCoreUpdate] = useState(
    readCoreUpdatePending
  );
  const [waitingSeconds, setWaitingSeconds] = useState(0);
  const nativeStatus = useNativeUpdateProgress();
  const progress = nativeStatus.data?.progress;
  const { packageUpdateMechanism, packageUpdateMechanismMessage } =
    useSystemStatusData();

  const { shortDateFormat, longDateFormat, timeFormat, layoutDensity } =
    useUiSettingsValues();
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
  // Keep settings fetch for the existing update safety gate; the
  // Automatic Update Settings presentation is intentionally hidden.
  // Backend scheduler/configuration endpoints remain untouched.
  const { isFetched: isSettingsFetched, error: settingsError } =
    useManageUpdateSettings();

  const executeCommand = useExecuteCommand();
  const [isMajorUpdateModalOpen, setIsMajorUpdateModalOpen] = useState(false);
  const [activeChangelog, setActiveChangelog] = useState<
    'core' | 'api' | 'artwork' | null
  >(null);
  const [componentHistory, setComponentHistory] = useState<ComponentHistories>({
    api: {
      installedVersion: 'Unavailable',
      latestVersion: 'Unavailable',
      releases: [],
    },
    artwork: {
      installedVersion: 'Unavailable',
      latestVersion: 'Unavailable',
      releases: [],
    },
  });
  const closeChangelog = useCallback(() => setActiveChangelog(null), []);
  const [createUpdateBackup, setCreateUpdateBackup] = useState(true);
  const [refreshRequestId, setRefreshRequestId] = useState(0);
  const isPopulated = isUpdatesFetched && isSettingsFetched;
  const hasError = !!(updatesError || settingsError);
  const hasUpdates =
    isUpdatesFetched && isPopulated && !hasError && updates.length > 0;
  const wasInstallingUpdate = usePrevious(isInstallingUpdate);

  // Core update progress belongs to this page, not to a full-screen modal.
  // The pending version survives a native restart via non-secret session state.
  useEffect(() => {
    const updateStarted = () => {
      setPendingCoreUpdate(readCoreUpdatePending());
      setWaitingSeconds(0);
    };

    window.addEventListener(CORE_UPDATE_STARTED_EVENT, updateStarted);
    return () =>
      window.removeEventListener(CORE_UPDATE_STARTED_EVENT, updateStarted);
  }, []);

  useEffect(() => {
    if (!pendingCoreUpdate && progress?.state !== 'running') return;

    const tick = () => {
      setWaitingSeconds(
        Math.max(
          0,
          Math.floor(
            (Date.now() -
              (pendingCoreUpdate?.startedAt ??
                Date.parse(progress?.startedUtc || ''))) /
              1000
          )
        )
      );
    };

    tick();
    const timer = window.setInterval(tick, 1000);
    return () => window.clearInterval(timer);
  }, [pendingCoreUpdate, progress?.state, progress?.startedUtc]);

  const commandQueuedAt = Date.parse(updateCommand?.queued || '');
  const updateCommandFailed =
    !!pendingCoreUpdate &&
    updateCommand?.status === 'failed' &&
    Number.isFinite(commandQueuedAt) &&
    commandQueuedAt >= pendingCoreUpdate.startedAt - 5000;
  const processActive =
    progress?.state === 'running' && progress.processRunning;
  const terminal = isTerminalUpdate(progress?.state);
  const statusUnavailable =
    nativeStatus.isError || progress?.state === 'unknown';
  const requiresRecovery =
    progress?.requiresRecovery === true && !processActive;
  const updateSlow = !!pendingCoreUpdate && waitingSeconds >= 45;
  // A browser hint cannot prove an updater exists. Give a submitted command
  // time to start, then require fresh server evidence before declaring a state.
  const awaitingStart =
    !!pendingCoreUpdate &&
    !isInstallingUpdate &&
    !processActive &&
    waitingSeconds < 30;
  const updateBusy =
    isInstallingUpdate ||
    requiresRecovery ||
    !!processActive ||
    awaitingStart ||
    (!!pendingCoreUpdate && statusUnavailable);
  const details = nativeStatus.data
    ? updateProgressDetails(nativeStatus.data)
    : undefined;
  const elapsedSeconds = progress?.startedUtc
    ? Math.max(
        0,
        Math.floor(
          ((terminal
            ? Date.parse(progress.updatedUtc || '')
            : Date.parse(nativeStatus.data?.observedUtc || '')) -
            Date.parse(progress.startedUtc)) /
            1000
        )
      )
    : waitingSeconds;

  useEffect(() => {
    if (
      !pendingCoreUpdate ||
      nativeStatus.isError ||
      !progress ||
      isInstallingUpdate ||
      processActive
    )
      return;
    const belongsToRequest =
      Date.parse(progress.startedUtc || '') >=
      pendingCoreUpdate.startedAt - 5000;

    if (
      updateCommandFailed ||
      (terminal && belongsToRequest) ||
      (waitingSeconds >= 30 && (terminal || progress.state === 'idle'))
    ) {
      clearCoreUpdatePending();
      setPendingCoreUpdate(null);
    }
  }, [
    pendingCoreUpdate,
    nativeStatus.isError,
    progress,
    isInstallingUpdate,
    processActive,
    updateCommandFailed,
    terminal,
    waitingSeconds,
  ]);

  const { refetch: refetchNativeStatus } = nativeStatus;
  const retryUpdateConnection = useCallback(() => {
    refetchNativeStatus().catch(() => undefined);
  }, [refetchNativeStatus]);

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

  const coreChangelogReleases = useMemo(
    () => getCoreChangelogReleases(updates),
    [updates]
  );

  const latestRelease = updates[0];
  const latestVersion = latestRelease?.version || currentVersion;
  const currentVersionLabel = formatAppVersion(currentVersion);
  const latestVersionLabel = formatAppVersion(latestVersion);
  const isUpToDate =
    isPopulated && !hasError && hasUpdates && !hasUpdateToInstall;

  const handleCheckForUpdatesPress = useCallback(() => {
    // Re-query the existing GitHub-backed, manifest-validated update feed.
    // Check Core and ask the independent API gateway to refresh its own
    // API and MVArtwork release status. No install is triggered here.
    setRefreshRequestId((value) => value + 1);
    refetchUpdates().catch(() => undefined);
  }, [refetchUpdates]);

  const handleInstallLatestPress = useCallback(() => {
    if (isMajorUpdate) {
      setIsMajorUpdateModalOpen(true);
    } else {
      markCoreUpdatePending(currentVersion);
      executeCommand({
        name: CommandNames.ApplicationUpdate,
        createBackup: createUpdateBackup,
      });
    }
  }, [
    isMajorUpdate,
    setIsMajorUpdateModalOpen,
    executeCommand,
    createUpdateBackup,
    currentVersion,
  ]);

  const handleInstallLatestMajorVersionPress = useCallback(() => {
    setIsMajorUpdateModalOpen(false);

    markCoreUpdatePending(currentVersion);
    executeCommand({
      name: CommandNames.ApplicationUpdate,
      installMajorUpdate: true,
      createBackup: createUpdateBackup,
    });
  }, [
    setIsMajorUpdateModalOpen,
    executeCommand,
    createUpdateBackup,
    currentVersion,
  ]);

  const handleCancelMajorVersionPress = useCallback(() => {
    setIsMajorUpdateModalOpen(false);
  }, [setIsMajorUpdateModalOpen]);

  return (
    <PageContent title={translate('Updates')}>
      <PageContentBody>
        <div className={styles.installer} data-ui-density={layoutDensity}>
          {(pendingCoreUpdate ||
            (progress && progress.state !== 'idle') ||
            (statusUnavailable && packageUpdateMechanism === 'builtIn')) && (
            <section
              className={styles.updateProgress}
              role="status"
              aria-live="polite"
              aria-label="Media Vision update and automatic reconnect"
            >
              {(processActive || isInstallingUpdate || awaitingStart) &&
                !statusUnavailable && (
                  <LoadingIndicator
                    className={styles.updateLoader}
                    rippleClassName={styles.updateRipple}
                    size={72}
                  />
                )}
              <h3 data-mv-heading="section">
                {statusUnavailable
                  ? 'Update status unavailable'
                  : progress?.state === 'interrupted'
                  ? 'Media Vision update interrupted'
                  : progress?.state === 'rolledBack'
                  ? 'Media Vision update rolled back'
                  : updateCommandFailed || progress?.state === 'failed'
                  ? 'Media Vision update failed'
                  : progress?.state === 'completed' && !awaitingStart
                  ? 'Media Vision update completed'
                  : processActive || isInstallingUpdate
                  ? 'Updating Media Vision'
                  : 'Awaiting update confirmation'}
              </h3>
              <p>
                {statusUnavailable
                  ? 'Unable to verify the current updater. Last reported information may be stale.'
                  : awaitingStart
                  ? 'Waiting for the server to confirm the update has started.'
                  : updateCommandFailed
                  ? updateCommand.message ||
                    updateCommand.exception ||
                    'The update command reported a failure.'
                  : progress?.state === 'interrupted'
                  ? 'The recorded updater process is no longer running. Check the installed version and update logs before retrying.'
                  : details?.stage ||
                    updateCommand?.message ||
                    'Waiting for server-reported progress.'}
              </p>
              {requiresRecovery && (
                <p>
                  Installation or rollback was interrupted. Preserve the
                  rollback backup and inspect the update logs before recovery.
                  Further in-app updates are blocked.
                </p>
              )}
              {progress?.state !== 'idle' && progress?.targetVersion && (
                <p>
                  Target version: v{formatAppVersion(progress.targetVersion)}
                </p>
              )}
              {details?.percent != null && (
                <>
                  <progress
                    max={100}
                    value={details.percent}
                    aria-label="Current backup stage progress"
                  />
                  <p>
                    {(details.processed / 1048576).toFixed(1)} /{' '}
                    {(details.total / 1048576).toFixed(1)} MiB ·{' '}
                    {details.percent}%
                  </p>
                </>
              )}
              {progress && progress.state !== 'idle' && (
                <>
                  <p>
                    Updater process:{' '}
                    {statusUnavailable
                      ? 'Unverified'
                      : processActive
                      ? (progress.owner === 'updater'
                          ? 'Detached updater'
                          : 'Core preparation') +
                        ' running (PID ' +
                        progress.processId +
                        ')'
                      : 'Not running'}
                  </p>
                  {Number.isFinite(elapsedSeconds) && (
                    <p>
                      Elapsed: {Math.floor(elapsedSeconds / 60)}m{' '}
                      {elapsedSeconds % 60}s
                    </p>
                  )}
                  {details?.updatedUtc && (
                    <p>
                      Last activity:{' '}
                      {formatDateTime(
                        details.updatedUtc,
                        longDateFormat,
                        timeFormat
                      )}
                    </p>
                  )}
                </>
              )}
              {(updateSlow ||
                statusUnavailable ||
                updateCommandFailed ||
                terminal) && (
                <button
                  className={styles.secondaryButton}
                  type="button"
                  onClick={retryUpdateConnection}
                >
                  Retry connection
                </button>
              )}
            </section>
          )}

          <div
            className={styles.statGrid}
            aria-label="Installed and available versions"
          >
            <div className={styles.stat}>
              <span>Installed Core</span>
              <strong>{'v' + currentVersionLabel}</strong>
            </div>
            <div className={styles.stat}>
              <span>Latest Core</span>
              <strong>
                {!isUpdatesFetched && isLoadingUpdates
                  ? 'Checking…'
                  : hasUpdates
                  ? 'v' + latestVersionLabel
                  : 'Unavailable'}
              </strong>
            </div>
          </div>

          {activeChangelog === 'core' && (
            <ComponentChangelog
              key="core"
              product="Media Vision Core"
              installedVersion={currentVersionLabel}
              latestVersion={latestVersionLabel}
              releases={coreChangelogReleases}
              onClose={closeChangelog}
            />
          )}
          {activeChangelog && activeChangelog !== 'core' && (
            <ComponentChangelog
              key={activeChangelog}
              product={
                activeChangelog === 'api' ? 'Media Vision API' : 'MVArtwork'
              }
              installedVersion={
                componentHistory[activeChangelog].installedVersion
              }
              latestVersion={componentHistory[activeChangelog].latestVersion}
              releases={componentHistory[activeChangelog].releases}
              onClose={closeChangelog}
            />
          )}

          <section className={styles.card} aria-label="Core update status">
            <div className={styles.statusRow}>
              <div>
                <h3>
                  {hasError
                    ? 'Update status unavailable'
                    : hasUpdateToInstall
                    ? 'Media Vision update available'
                    : isUpToDate
                    ? 'Media Vision is up to date'
                    : 'Checking for releases'}
                </h3>
                <p>
                  {hasError
                    ? 'Could not check the official release feed or settings.'
                    : hasUpdateToInstall
                    ? 'A newer verified Stable release is available.'
                    : isUpToDate
                    ? 'The installed version matches the latest available Stable release.'
                    : 'Checking the official verified Stable release feed.'}
                </p>
              </div>
              <span
                className={
                  styles.stateBadge +
                  ' ' +
                  (hasError
                    ? styles.warning
                    : hasUpdateToInstall
                    ? styles.available
                    : isUpToDate
                    ? styles.upToDate
                    : styles.neutral)
                }
              >
                {hasError
                  ? 'Check unavailable'
                  : hasUpdateToInstall
                  ? 'Update available'
                  : isUpToDate
                  ? 'Up to date'
                  : 'Checking'}
              </span>
            </div>
          </section>

          <section className={styles.card} aria-label="Core release details">
            <h3 data-mv-heading="section">Core release details</h3>
            <div className={styles.releaseFacts}>
              <div>
                <span>Asset</span>
                <strong>{latestRelease?.fileName || 'Unavailable'}</strong>
              </div>
              <div>
                <span>Size</span>
                <strong>
                  {latestRelease?.fileSize
                    ? (latestRelease.fileSize / 1000000).toFixed(1) + ' MB'
                    : 'Unavailable'}
                </strong>
              </div>
              <div>
                <span>Published</span>
                <strong>
                  {latestRelease
                    ? formatDateTime(
                        latestRelease.releaseDate,
                        longDateFormat,
                        timeFormat
                      )
                    : 'Unavailable'}
                </strong>
              </div>
              <div className={styles.checkRow}>
                <button
                  type="button"
                  className={styles.checkButton}
                  disabled={
                    !isSettingsFetched || updateBusy || isCheckingForUpdates
                  }
                  onClick={handleCheckForUpdatesPress}
                >
                  {isCheckingForUpdates ? 'Checking…' : '⟳ Check for updates'}
                </button>
              </div>
            </div>
          </section>

          <section className={styles.card} aria-label="Media Vision components">
            <h3 data-mv-heading="section">Components</h3>
            <p>
              Install and update independently managed components here.
              Changelogs remain available whenever verified release information
              exists.
            </p>
            <div className={styles.component}>
              <div className={styles.componentInfo}>
                <strong
                  className={styles.componentTitle}
                  data-mv-heading="section"
                >
                  Media Vision Core
                </strong>
                <div className={styles.componentVersion}>
                  {'v' +
                    currentVersionLabel +
                    ' → ' +
                    (hasUpdates ? 'v' + latestVersionLabel : 'Unavailable')}
                </div>
                <div className={styles.componentRelease}>
                  {latestRelease
                    ? 'Latest Stable v' +
                      latestVersionLabel +
                      ' · ' +
                      formatDate(latestRelease.releaseDate, shortDateFormat)
                    : 'Verified public release information unavailable'}
                </div>
              </div>
              <div className={styles.componentRight}>
                <div className={styles.componentActions}>
                  {!hasUpdateToInstall && (
                    <span role="status" className={styles.successText}>
                      {hasError
                        ? 'Status unavailable'
                        : isUpToDate
                        ? 'Up to date'
                        : 'Checking…'}
                    </span>
                  )}
                  {hasUpdateToInstall && (
                    <span role="status" className={styles.availableText}>
                      Update available
                    </span>
                  )}
                  <button
                    type="button"
                    className={styles.secondaryButton}
                    disabled={!hasUpdates}
                    aria-expanded={activeChangelog === 'core'}
                    onClick={() =>
                      setActiveChangelog(
                        activeChangelog === 'core' ? null : 'core'
                      )
                    }
                  >
                    Changelog
                  </button>
                  {hasUpdateToInstall &&
                    packageUpdateMechanism === 'builtIn' && (
                      <SpinnerButton
                        kind={kinds.PRIMARY}
                        isSpinning={!!processActive || isInstallingUpdate}
                        isDisabled={
                          updateBusy || statusUnavailable || !progress
                        }
                        onPress={handleInstallLatestPress}
                      >
                        Install latest
                      </SpinnerButton>
                    )}
                </div>
                {hasUpdateToInstall && packageUpdateMechanism === 'builtIn' && (
                  <div className={styles.backupControls}>
                    <label className={styles.backupOption}>
                      <input
                        type="checkbox"
                        checked={createUpdateBackup}
                        disabled={updateBusy || statusUnavailable || !progress}
                        onChange={(event) =>
                          setCreateUpdateBackup(event.target.checked)
                        }
                      />
                      Create backup before updating
                    </label>
                  </div>
                )}
              </div>
              {hasUpdateToInstall && packageUpdateMechanism !== 'builtIn' && (
                <div className={styles.externalWarning}>
                  {externalUpdaterPrefix}{' '}
                  <InlineMarkdown
                    data={
                      packageUpdateMechanismMessage ||
                      externalUpdaterMessages[packageUpdateMechanism] ||
                      externalUpdaterMessages.external
                    }
                  />
                </div>
              )}
            </div>
            <MvApiComponents
              refreshRequestId={refreshRequestId}
              expandedChangelog={activeChangelog}
              setExpandedChangelog={setActiveChangelog}
              onHistory={setComponentHistory}
            />
            <p className={styles.footnote}>
              Install only verified Stable releases for each independent
              product. Each component updates independently; the original
              rollback and release-integrity checks remain in place.
            </p>
          </section>

          {updatesError && (
            <div className={styles.externalWarning}>
              {translate('FailedToFetchUpdates')}
            </div>
          )}
          {settingsError && (
            <div className={styles.externalWarning}>
              {translate('FailedToFetchSettings')}
            </div>
          )}
          <ConfirmModal
            isOpen={isMajorUpdateModalOpen}
            kind={kinds.WARNING}
            title={translate('InstallMajorVersionUpdate')}
            message={<div>{translate('InstallMajorVersionUpdateMessage')}</div>}
            confirmLabel={translate('Install')}
            onConfirm={handleInstallLatestMajorVersionPress}
            onCancel={handleCancelMajorVersionPress}
          />
        </div>
      </PageContentBody>
    </PageContent>
  );
}

export default Updates;
