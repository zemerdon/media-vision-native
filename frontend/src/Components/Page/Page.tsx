/* eslint-disable no-nested-ternary -- Update reconnect messages are exhaustive status variants. */
import moment from 'moment-timezone';
import React, { useCallback, useEffect, useState } from 'react';
import { saveDimensions, useAppValue } from 'App/appStore';
import AppUpdatedModal from 'App/AppUpdatedModal';
import ColorImpairedContext from 'App/ColorImpairedContext';
import ConnectionLostModal from 'App/ConnectionLostModal';
import CommandNames from 'Commands/CommandNames';
import { useCommand } from 'Commands/useCommands';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import SignalRListener from 'Components/SignalRListener';
import AuthenticationRequiredModal from 'FirstRun/AuthenticationRequiredModal';
import useAppPage from 'Helpers/Hooks/useAppPage';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import { useSystemStatusData } from 'System/Status/useSystemStatus';
import {
  clearCoreUpdatePending,
  CORE_UPDATE_STARTED_EVENT,
  markCoreUpdatePending,
  readCoreUpdatePending,
  verifiedUpdateReloadUrl,
} from 'System/Updates/postUpdateRefresh';
import getQueryPath from 'Utilities/Fetch/getQueryPath';
import ErrorPage from './ErrorPage';
import PageHeader from './Header/PageHeader';
import LoadingPage from './LoadingPage';
import PageSidebar from './Sidebar/PageSidebar';
import styles from './Page.css';

interface PageProps {
  children: React.ReactNode;
}

function Page({ children }: PageProps) {
  const isUpdated = useAppValue('isUpdated');
  const isDisconnected = useAppValue('isDisconnected');
  const version = useAppValue('version');
  const updateCommand = useCommand(CommandNames.ApplicationUpdate);
  const [pendingCoreUpdate, setPendingCoreUpdate] = useState(
    readCoreUpdatePending
  );
  const [waitingSeconds, setWaitingSeconds] = useState(0);
  const { hasError, errors, isPopulated, isLocalStorageSupported } =
    useAppPage();
  const [isUpdatedModalOpen, setIsUpdatedModalOpen] = useState(() => {
    // Show applied changelog on the NEW WebUI, never on a stale pre-update
    // document. The page is only reloaded after live version verification.
    try {
      const raw = sessionStorage.getItem('mv-show-updated-notes');
      if (!raw) return false;
      sessionStorage.removeItem('mv-show-updated-notes');
      return JSON.parse(raw)?.version === window.MediaVision.version;
    } catch {
      return false;
    }
  });
  const [isConnectionLostModalOpen, setIsConnectionLostModalOpen] =
    useState(false);

  const { enableColorImpairedMode, timeZone } = useUiSettingsValues();
  const { authentication } = useSystemStatusData();

  const authenticationEnabled = authentication !== 'none';

  const handleUpdatedModalClose = useCallback(() => {
    setIsUpdatedModalOpen(false);
  }, []);

  const handleResize = useCallback(() => {
    saveDimensions({
      width: window.innerWidth,
      height: window.innerHeight,
    });
  }, []);

  useEffect(() => {
    window.addEventListener('resize', handleResize);

    return () => {
      window.removeEventListener('resize', handleResize);
    };
  }, [handleResize]);

  useEffect(() => {
    if (isDisconnected && !pendingCoreUpdate) {
      setIsConnectionLostModalOpen(true);
    }
  }, [isDisconnected, pendingCoreUpdate]);

  // Keep the visual update state across native backend restarts and page
  // navigation. The real installed version is verified below before reload.
  useEffect(() => {
    const started = () => {
      setPendingCoreUpdate(readCoreUpdatePending());
      setWaitingSeconds(0);
    };

    window.addEventListener(CORE_UPDATE_STARTED_EVENT, started);
    return () => window.removeEventListener(CORE_UPDATE_STARTED_EVENT, started);
  }, []);

  useEffect(() => {
    if (!pendingCoreUpdate) return;

    const tick = () => {
      setWaitingSeconds(
        Math.floor((Date.now() - pendingCoreUpdate.startedAt) / 1000)
      );
    };

    tick();
    const timer = window.setInterval(tick, 1000);
    return () => window.clearInterval(timer);
  }, [pendingCoreUpdate]);

  const updateCommandTime = Date.parse(updateCommand?.queued || '');
  const updateCommandFailed =
    !!pendingCoreUpdate &&
    updateCommand?.status === 'failed' &&
    Number.isFinite(updateCommandTime) &&
    updateCommandTime >= pendingCoreUpdate.startedAt - 5000;
  const updateTimedOut = !!pendingCoreUpdate && waitingSeconds >= 600;
  const updateSlow = !!pendingCoreUpdate && waitingSeconds >= 45;

  const retryUpdateConnection = useCallback(() => {
    if (!pendingCoreUpdate) return;
    // Retry status verification only; NEVER repeat a privileged install.
    markCoreUpdatePending(pendingCoreUpdate.previousVersion);
  }, [pendingCoreUpdate]);

  useEffect(() => {
    let active = true;
    let checking = false;

    const refreshWhenInstalledVersionChanges = async () => {
      const pending = readCoreUpdatePending();

      if ((!isUpdated && !pending) || checking) return;

      checking = true;

      try {
        // Query the real running native service, bypassing browser and
        // React Query cache. The update command can restart SignalR before
        // the new HTML/JS bundle is available.
        const path = getQueryPath('/system/status');
        const url = `${
          path + (path.includes('?') ? '&' : '?')
        }_mv_version_check=${Date.now()}`;
        const response = await fetch(url, {
          method: 'GET',
          cache: 'no-store',
          credentials: 'same-origin',
          headers: {
            'X-Api-Key': window.MediaVision.apiKey,
            'X-MediaVision-Client': 'MediaVision',
          },
        });

        if (!response.ok || !active) return;

        const status = (await response.json()) as { version?: string };
        const installed = status.version;

        if (
          !installed ||
          installed === window.MediaVision.version ||
          (pending && installed === pending.previousVersion) ||
          (isUpdated && version !== installed) ||
          !active
        ) {
          return;
        }

        clearCoreUpdatePending();

        try {
          sessionStorage.setItem(
            'mv-show-updated-notes',
            JSON.stringify({ version: installed })
          );
        } catch {
          // A fresh WebUI is more important than a changelog modal.
        }

        // A new document request defeats stale Webpack entrypoints and keeps
        // the selected route, update mode, and other user preferences.
        window.location.replace(verifiedUpdateReloadUrl(installed));
      } catch {
        // The service may be restarting. Poll again after reconnection.
      } finally {
        checking = false;
      }
    };

    refreshWhenInstalledVersionChanges().catch(() => undefined);
    const timer = window.setInterval(refreshWhenInstalledVersionChanges, 4000);

    return () => {
      active = false;
      window.clearInterval(timer);
    };
  }, [isUpdated, version]);

  useEffect(() => {
    try {
      moment.tz.setDefault(timeZone);
    } catch (error) {
      console.error(
        `Error converting to timezone ${timeZone}. Using system timezone.`,
        error
      );
    }
  }, [timeZone]);

  if (hasError || !isLocalStorageSupported) {
    return (
      <ErrorPage
        {...errors}
        version={version}
        isLocalStorageSupported={isLocalStorageSupported}
      />
    );
  }

  if (!isPopulated) {
    return <LoadingPage />;
  }

  return (
    <ColorImpairedContext.Provider value={enableColorImpairedMode}>
      <div className={styles.page}>
        <SignalRListener />

        <PageHeader />

        <div className={styles.main}>
          <PageSidebar />

          {children}
        </div>

        <AppUpdatedModal
          isOpen={isUpdatedModalOpen}
          onModalClose={handleUpdatedModalClose}
        />

        <ConnectionLostModal
          isOpen={isConnectionLostModalOpen && !pendingCoreUpdate}
        />

        {pendingCoreUpdate && (
          <div
            className={styles.updateOverlay}
            role="status"
            aria-live="polite"
            aria-label="Media Vision update and automatic reconnect"
          >
            <div className={styles.updatePanel}>
              {!updateCommandFailed && !updateTimedOut && (
                <LoadingIndicator size={60} />
              )}
              <h2>
                {updateCommandFailed
                  ? 'Media Vision update failed'
                  : updateTimedOut
                  ? 'Media Vision has not reconnected'
                  : 'Updating Media Vision'}
              </h2>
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
                <button type="button" onClick={retryUpdateConnection}>
                  Retry connection
                </button>
              )}
            </div>
          </div>
        )}

        <AuthenticationRequiredModal isOpen={!authenticationEnabled} />
      </div>
    </ColorImpairedContext.Provider>
  );
}

export default Page;
