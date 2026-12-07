/* eslint-disable no-nested-ternary -- Update reconnect messages are exhaustive status variants. */
import moment from 'moment-timezone';
import React, { useCallback, useEffect, useState } from 'react';
import { saveDimensions, useAppValue } from 'App/appStore';
import ColorImpairedContext from 'App/ColorImpairedContext';
import ConnectionLostModal from 'App/ConnectionLostModal';
import SignalRListener from 'Components/SignalRListener';
import AuthenticationRequiredModal from 'FirstRun/AuthenticationRequiredModal';
import { needsAuthenticationSetup } from 'FirstRun/authenticationSetup';
import useAppPage from 'Helpers/Hooks/useAppPage';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import { useSystemStatusData } from 'System/Status/useSystemStatus';
import { isTerminalUpdate } from 'System/Updates/nativeUpdateProgress';
import {
  clearCoreUpdatePending,
  CORE_UPDATE_STARTED_EVENT,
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
  const [pendingCoreUpdate, setPendingCoreUpdate] = useState(
    readCoreUpdatePending
  );
  const { hasError, errors, isPopulated, isLocalStorageSupported } =
    useAppPage();
  const [isConnectionLostModalOpen, setIsConnectionLostModalOpen] =
    useState(false);

  const { enableColorImpairedMode, timeZone } = useUiSettingsValues();
  const { authentication, authenticationSetupRequired } = useSystemStatusData();

  // Older backends retain the original first-run behavior.
  const requiresAuthenticationSetup = needsAuthenticationSetup(
    authentication,
    authenticationSetupRequired
  );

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
    };

    window.addEventListener(CORE_UPDATE_STARTED_EVENT, started);
    return () => window.removeEventListener(CORE_UPDATE_STARTED_EVENT, started);
  }, []);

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
          pending &&
          installed === pending.previousVersion &&
          Date.now() - pending.startedAt >= 30000
        ) {
          const reply = await fetch(getQueryPath('/update/progress'), {
            cache: 'no-store',
            credentials: 'same-origin',
            headers: {
              'X-Api-Key': window.MediaVision.apiKey,
              'X-MediaVision-Client': 'MediaVision',
            },
          });

          if (reply.ok && active) {
            const result = await reply.json();
            const progress = result.progress;

            if (isTerminalUpdate(progress?.state)) {
              clearCoreUpdatePending();
            }
          }
        }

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

        <ConnectionLostModal
          isOpen={isConnectionLostModalOpen && !pendingCoreUpdate}
        />

        <AuthenticationRequiredModal isOpen={requiresAuthenticationSetup} />
      </div>
    </ColorImpairedContext.Provider>
  );
}

export default Page;
