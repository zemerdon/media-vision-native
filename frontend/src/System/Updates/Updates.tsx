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
import MvApiComponents from './MvApiComponents';
import {
  CORE_UPDATE_STARTED_EVENT,
  markCoreUpdatePending,
  readCoreUpdatePending,
} from './postUpdateRefresh';
import { getCoreChangelogReleases } from './coreChangelog';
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
  const [showChangelog, setShowChangelog] = useState(false);
  const [expandedChangelogGroups, setExpandedChangelogGroups] = useState<
    Record<string, boolean>
  >({});
  const [expandedChangelogReleases, setExpandedChangelogReleases] = useState<
    Record<string, boolean>
  >({});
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
    if (!pendingCoreUpdate) return;

    const tick = () => {
      setWaitingSeconds(
        Math.max(
          0,
          Math.floor((Date.now() - pendingCoreUpdate.startedAt) / 1000)
        )
      );
    };

    tick();
    const timer = window.setInterval(tick, 1000);
    return () => window.clearInterval(timer);
  }, [pendingCoreUpdate]);

  const commandQueuedAt = Date.parse(updateCommand?.queued || '');
  const updateCommandFailed =
    !!pendingCoreUpdate &&
    updateCommand?.status === 'failed' &&
    Number.isFinite(commandQueuedAt) &&
    commandQueuedAt >= pendingCoreUpdate.startedAt - 5000;
  const updateTimedOut = !!pendingCoreUpdate && waitingSeconds >= 600;
  const updateSlow = !!pendingCoreUpdate && waitingSeconds >= 45;

  const retryUpdateConnection = useCallback(() => {
    if (!pendingCoreUpdate) return;

    // This restarts only the read-only installed-version check, never POSTs
    // another update or bypasses native backup and manifest verification.
    markCoreUpdatePending(pendingCoreUpdate.previousVersion);
  }, [pendingCoreUpdate]);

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

  const changelogGroups = useMemo(() => {
    const releases = getCoreChangelogReleases(updates);
    const groups: Array<{
      key: string;
      releases: typeof releases;
    }> = [];

    releases.forEach((release) => {
      const parts = release.version.split('.');
      const key = 'v' + parts.slice(0, 2).join('.') + '.x';
      let group = groups.find((entry) => entry.key === key);

      if (!group) {
        group = { key, releases: [] };
        groups.push(group);
      }

      group.releases.push(release);
    });
    return groups;
  }, [updates]);

  const latestRelease = updates[0];
  const latestVersion = latestRelease?.version || currentVersion;
  const currentVersionLabel = formatAppVersion(currentVersion);
  const latestVersionLabel = formatAppVersion(latestVersion);
  const isUpToDate =
    isPopulated && !hasError && hasUpdates && !hasUpdateToInstall;

  useEffect(() => {
    if (!showChangelog) return;

    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setShowChangelog(false);
    };

    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [showChangelog]);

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
          {pendingCoreUpdate && (
            <section
              className={styles.updateProgress}
              role="status"
              aria-live="polite"
              aria-label="Media Vision update and automatic reconnect"
            >
              {!updateCommandFailed && !updateTimedOut && (
                <LoadingIndicator
                  className={styles.updateLoader}
                  rippleClassName={styles.updateRipple}
                  size={72}
                />
              )}
              <h3>
                {updateCommandFailed
                  ? 'Media Vision update failed'
                  : updateTimedOut
                  ? 'Media Vision has not reconnected'
                  : 'Updating Media Vision'}
              </h3>
              <p>
                {updateCommandFailed
                  ? updateCommand.message ||
                    updateCommand.exception ||
                    'The update command reported a failure.'
                  : updateTimedOut
                  ? 'The previous version is still running or the service is unavailable. Check the update task and logs before retrying an installation.'
                  : updateSlow
                  ? 'Still waiting for Media Vision to reconnect…'
                  : 'Performing update. Media Vision will automatically reconnect.'}
              </p>
              {(updateSlow || updateTimedOut || updateCommandFailed) && (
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

          {showChangelog && (
            <section
              className={styles.changelogInline}
              aria-label="Media Vision Core changelog"
            >
              <div className={styles.sectionHeading}>
                <div>
                  <h3 data-mv-heading="section">Media Vision Core changelog</h3>
                  <p>
                    {'Installed v' +
                      currentVersionLabel +
                      ' · Latest v' +
                      latestVersionLabel}
                  </p>
                </div>
                <button
                  type="button"
                  className={styles.secondaryButton}
                  onClick={() => setShowChangelog(false)}
                >
                  Close
                </button>
              </div>
              {changelogGroups.length ? (
                changelogGroups.map((group) => {
                  const showAll = expandedChangelogGroups[group.key] === true;
                  const visible = showAll
                    ? group.releases
                    : group.releases.slice(0, 5);
                  return (
                    <div key={group.key} className={styles.changelogGroup}>
                      <h4>
                        {group.key}
                        <small>{group.releases.length} releases</small>
                      </h4>
                      {visible.map((release) => {
                        const allItems = [
                          ...release.highlights,
                          ...release.more,
                        ];
                        const showFullRelease =
                          expandedChangelogReleases[release.version] === true;
                        const visibleItems = showFullRelease
                          ? allItems
                          : release.highlights;
                        const hiddenCount = allItems.length - release.highlights.length;
                        return (
                          <article
                            key={release.version}
                            className={styles.changelogRelease}
                          >
                            <div className={styles.changelogTitle}>
                              <strong>{'v' + release.version}</strong>
                              <span>
                                {formatDate(
                                  release.releaseDate,
                                  shortDateFormat
                                )}
                              </span>
                            </div>
                            <ul className={styles.changelogHighlights}>
                              {visibleItems.map((highlight, index) => (
                                <li key={index}>{highlight}</li>
                              ))}
                            </ul>
                            {hiddenCount > 0 && (
                              <button
                                type="button"
                                className={styles.changelogPatchMore}
                                aria-expanded={showFullRelease}
                                aria-label={
                                  (showFullRelease ? 'Less' : 'More') +
                                  ' details for v' +
                                  release.version
                                }
                                onClick={() =>
                                  setExpandedChangelogReleases((current) => ({
                                    ...current,
                                    [release.version]: !showFullRelease,
                                  }))
                                }
                              >
                                {showFullRelease
                                  ? 'Less'
                                  : 'More (' + hiddenCount + ')'}
                              </button>
                            )}
                          </article>
                        );
                      })}
                      {group.releases.length > 5 && (
                        <button
                          type="button"
                          className={styles.changelogMore}
                          aria-expanded={showAll}
                          aria-label={
                            (showAll ? 'Less' : 'More') +
                            ' releases in ' +
                            group.key
                          }
                          onClick={() =>
                            setExpandedChangelogGroups((current) => ({
                              ...current,
                              [group.key]: !showAll,
                            }))
                          }
                        >
                          {showAll
                            ? 'Less releases'
                            : 'More releases (' + (group.releases.length - 5) + ')'}
                        </button>
                      )}
                    </div>
                  );
                })
              ) : (
                <p>No Stable changelog is available.</p>
              )}
            </section>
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
                    !isSettingsFetched ||
                    isInstallingUpdate ||
                    isCheckingForUpdates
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
                    onClick={() => setShowChangelog(true)}
                  >
                    Changelog
                  </button>
                  {hasUpdateToInstall &&
                    packageUpdateMechanism === 'builtIn' && (
                      <SpinnerButton
                        kind={kinds.PRIMARY}
                        isSpinning={isInstallingUpdate}
                        isDisabled={!!pendingCoreUpdate}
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
                        disabled={isInstallingUpdate || !!pendingCoreUpdate}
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
            <MvApiComponents refreshRequestId={refreshRequestId} />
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
