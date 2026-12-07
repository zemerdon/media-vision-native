/* eslint-disable react/jsx-no-bind, no-nested-ternary -- Separate verified component controls use scoped handlers. */
import React, { useCallback, useEffect, useRef, useState } from 'react';
import { apiGet, apiPost, asObject, display } from 'MvApi/apiClient';
import formatAppVersion from 'Utilities/String/formatAppVersion';
import styles from './Updates.css';

function compareVersions(a: string, b: string): number {
  const one = a.split('.').map(Number);
  const two = b.split('.').map(Number);
  if (
    one.length !== 3 ||
    two.length !== 3 ||
    one.some((n) => !Number.isInteger(n)) ||
    two.some((n) => !Number.isInteger(n))
  )
    return 0;

  for (let i = 0; i < 3; i++) {
    if (one[i] !== two[i]) return one[i] > two[i] ? 1 : -1;
  }

  return 0;
}

type MvApiComponentsProps = {
  refreshRequestId: number;
};

function MvApiComponents({ refreshRequestId }: MvApiComponentsProps) {
  const [connected, setConnected] = useState(false);
  const failedChecks = useRef(0);
  const [api, setApi] = useState<Record<string, unknown>>({});
  const [control, setControl] = useState<Record<string, unknown>>({});
  const [artwork, setArtwork] = useState<Record<string, unknown>>({});
  const [artworkRelease, setArtworkRelease] = useState<Record<string, unknown>>(
    {}
  );
  const [job, setJob] = useState<Record<string, unknown>>({});
  const [message, setMessage] = useState('');
  const [messageError, setMessageError] = useState(false);
  const [busy, setBusy] = useState(false);
  const [pendingUpdate, setPendingUpdate] = useState<{
    product: 'api' | 'artwork';
    expectedVersion: string;
  } | null>(null);
  const pendingUpdateRef = useRef<typeof pendingUpdate>(null);
  const [showArtworkCompletion, setShowArtworkCompletion] = useState(false);
  const [checking, setChecking] = useState(true);
  const [expandedChangelog, setExpandedChangelog] = useState<
    'api' | 'artwork' | null
  >(null);

  const refresh = useCallback(async () => {
    setChecking(true);

    try {
      const health = await apiGet('keys');
      if (!Array.isArray(health.keys)) throw new Error('Wrong endpoint');
      const [updater, poster, posterVersions, posterJob] =
        await Promise.allSettled([
          apiGet('updates/control'),
          apiGet('artwork/status'),
          apiGet('artwork/releases'),
          apiGet('artwork/job'),
        ]);
      const value = (result: PromiseSettledResult<Record<string, unknown>>) =>
        result.status === 'fulfilled' ? result.value : {};
      const updaterControl = value(updater);
      const channel = 'stable';
      const versionResult = await Promise.allSettled([
        apiGet(`updates?channel=${channel}`),
      ]);
      failedChecks.current = 0;
      setConnected(true);
      const releases = value(versionResult[0]);
      const artworkStatus = value(poster);
      const artworkJob = value(posterJob);
      setApi(releases);
      setControl(updaterControl);
      setArtwork(artworkStatus);
      setArtworkRelease(value(posterVersions));

      // Accepted only means queued. The independent owner must report its
      // actual new version and the update job must finish.
      const pending = pendingUpdateRef.current;

      if (pending) {
        const installed = String(
          pending.product === 'api'
            ? releases.installedVersion || ''
            : artworkStatus.version || ''
        );
        const completed =
          installed === pending.expectedVersion &&
          (pending.product === 'api'
            ? asObject(updaterControl.job).running !== true &&
              releases.updateAvailable === false
            : artworkJob.running !== true && artworkStatus.installed === true);

        if (completed) {
          pendingUpdateRef.current = null;
          setPendingUpdate(null);
          setMessage('');
        }
      }

      // The standalone /admin/artwork/job returns a flat snapshot.
      // Keep last known progress on transient read errors.
      if (posterJob.status === 'fulfilled') {
        setJob(asObject(posterJob.value));
      }
    } catch {
      if (++failedChecks.current >= 3) setConnected(false);
    } finally {
      setChecking(false);
    }
  }, []);

  useEffect(() => {
    refresh().catch(() => undefined);
    const timer = window.setInterval(() => {
      if (document.visibilityState === 'visible') {
        refresh().catch(() => undefined);
      }
    }, 60000);

    const onFocus = () => {
      if (document.visibilityState === 'visible') {
        refresh().catch(() => undefined);
      }
    };

    window.addEventListener('focus', onFocus);
    document.addEventListener('visibilitychange', onFocus);

    return () => {
      window.clearInterval(timer);
      window.removeEventListener('focus', onFocus);
      document.removeEventListener('visibilitychange', onFocus);
    };
  }, [refresh]);

  // The global Core check explicitly refreshes both independent products.
  // The initial load and periodic status polling remain independent.
  useEffect(() => {
    if (refreshRequestId > 0) {
      refresh().catch(() => undefined);
    }
  }, [refresh, refreshRequestId]);

  const artworkRunning = job.running === true;
  const apiRunning = asObject(control.job).running === true;

  // APIs can temporarily disappear during their own native upgrades.
  // Continue read-only status checks until the actual installed version
  // changes instead of displaying the cached "update available" badge.
  useEffect(() => {
    if (!pendingUpdate && !apiRunning && !artworkRunning) return undefined;
    let inFlight = false;
    const timer = window.setInterval(() => {
      if (inFlight || document.visibilityState === 'hidden') return;
      inFlight = true;
      refresh()
        .catch(() => undefined)
        .finally(() => {
          inFlight = false;
        });
    }, 3500);
    return () => window.clearInterval(timer);
  }, [pendingUpdate, apiRunning, artworkRunning, refresh]);

  useEffect(() => {
    if (!showArtworkCompletion || job.running !== false || job.success !== true)
      return undefined;
    const timer = window.setTimeout(
      () => setShowArtworkCompletion(false),
      6500
    );
    return () => window.clearTimeout(timer);
  }, [showArtworkCompletion, job.running, job.success, job.finishedUtc]);

  async function install(path: string, payload: Record<string, unknown> = {}) {
    setBusy(true);
    setMessage('');
    setMessageError(false);

    try {
      const response = await apiPost(path, payload);

      if (response.accepted !== true) {
        throw new Error('The updater did not confirm acceptance.');
      }

      if (path.startsWith('artwork/')) {
        // The POST acknowledgment wraps its flat snapshot in a job property.
        // Subsequent GET /artwork/job responses are flat instead.
        const acceptedJob = asObject(response.job);
        setShowArtworkCompletion(true);
        setJob(
          acceptedJob.running === true
            ? acceptedJob
            : { running: true, stage: 'Awaiting MVArtwork job status' }
        );
        const target = String(artworkRelease.pinnedVersion || '');

        if (target) {
          pendingUpdateRef.current = {
            product: 'artwork',
            expectedVersion: target,
          };
          setPendingUpdate(pendingUpdateRef.current);
        }

        setMessage(
          'MVArtwork operation accepted. Tracking the independent updater below.'
        );
      } else {
        const expected = String(payload.version || '');

        if (expected) {
          pendingUpdateRef.current = {
            product: 'api',
            expectedVersion: expected,
          };
          setPendingUpdate(pendingUpdateRef.current);
        }

        setMessage(
          'MV API update accepted. Verifying the installed version automatically.'
        );
      }

      await refresh();
    } catch (error) {
      setMessageError(true);
      const reply = asObject(
        error && typeof error === 'object' && 'statusBody' in error
          ? error.statusBody
          : null
      );
      const reason =
        typeof reply.error === 'string'
          ? reply.error.slice(0, 180)
          : typeof reply.message === 'string'
          ? reply.message.slice(0, 180)
          : '';
      setMessage(
        reason
          ? `Updater rejected the request: ${reason}`
          : 'Updater unavailable or request not confirmed. Check the independent API updater before retrying.'
      );
    } finally {
      setBusy(false);
    }
  }

  const apiUpdate =
    api.updateAvailable === true &&
    !api.error &&
    pendingUpdate?.product !== 'api';
  const apiVersion = String(api.installedVersion || '');
  const latestApi = String(api.latestVersion || '');
  const apiJob = asObject(control.job);
  // Flat GET /admin/artwork/job response.
  const posterJob = job;
  const active = busy || apiJob.running === true || posterJob.running === true;
  const posterInstalled = artwork.installed === true;
  const currentArtwork = String(artwork.version || '');
  const pinnedArtwork = String(artworkRelease.pinnedVersion || '');
  const newPoster =
    posterInstalled &&
    pendingUpdate?.product !== 'artwork' &&
    compareVersions(pinnedArtwork, currentArtwork) > 0;
  const apiReleases = Array.isArray(api.releases)
    ? api.releases.map(asObject)
    : [];
  const artworkReleases = Array.isArray(artworkRelease.releases)
    ? artworkRelease.releases.map(asObject)
    : [];

  return (
    <>
      <div className={styles.component}>
        <div className={styles.componentInfo}>
          <strong className={styles.componentTitle} data-mv-heading="section">
            Media Vision API
          </strong>
          <div className={styles.componentVersion}>
            {connected
              ? `v${formatAppVersion(
                  display(apiVersion)
                )} → v${formatAppVersion(display(latestApi))}`
              : 'Not connected'}
          </div>
          <div className={styles.componentRelease}>
            Independent Stable release · Separate updater
          </div>
        </div>
        <div className={styles.componentRight}>
          <div className={styles.componentActions}>
            {pendingUpdate?.product === 'api' ? (
              <span role="status" className={styles.componentJobStatus}>
                Updating MV API · verifying installed version…
              </span>
            ) : (
              !apiUpdate && (
                <span role="status" className={styles.successText}>
                  {!connected
                    ? 'Checking…'
                    : checking
                    ? 'Checking…'
                    : api.error
                    ? 'Release check unavailable'
                    : 'Up to date'}
                </span>
              )
            )}
            {apiUpdate && (
              <span role="status" className={styles.availableText}>
                Update available
              </span>
            )}
            <button
              type="button"
              className={styles.secondaryButton}
              aria-expanded={expandedChangelog === 'api'}
              onClick={() =>
                setExpandedChangelog(expandedChangelog === 'api' ? null : 'api')
              }
            >
              {expandedChangelog === 'api' ? 'Hide changelog' : 'Changelog'}
            </button>
            {connected && apiUpdate && control.channel === 'stable' && (
              <button
                type="button"
                className={styles.secondaryButton}
                disabled={active || !/^\d+\.\d+\.\d+$/.test(latestApi)}
                onClick={() =>
                  install('updates/install', {
                    version: latestApi,
                    commit: null,
                  })
                }
              >
                Install verified MV API
              </button>
            )}
          </div>
        </div>
        {expandedChangelog === 'api' && (
          <div
            className={styles.changelogContent}
            aria-label="MV API changelog"
          >
            {apiReleases.length ? (
              apiReleases.map((release, index) => (
                <div
                  key={String(release.tag || index)}
                  className={styles.changelogEntry}
                >
                  <strong>{`v${formatAppVersion(
                    display(release.version)
                  )}`}</strong>
                  <p>
                    {display(
                      release.notes || 'See official GitHub release notes.'
                    )}
                  </p>
                </div>
              ))
            ) : (
              <p>Release notes are temporarily unavailable.</p>
            )}
            <a
              href="https://github.com/zemerdon/media-vision-api-native/releases"
              target="_blank"
              rel="noreferrer"
            >
              Official MV API release history
            </a>
          </div>
        )}
        {Boolean(apiJob.running) && (
          <p>MV API update: {display(apiJob.stage)}</p>
        )}
        {Boolean(apiJob.error) && <p>{display(apiJob.error)}</p>}
      </div>

      <div className={styles.component}>
        <div className={styles.componentInfo}>
          <strong className={styles.componentTitle} data-mv-heading="section">
            MVArtwork
          </strong>
          <div className={styles.componentVersion}>
            {connected
              ? `${
                  posterInstalled
                    ? `v${formatAppVersion(display(currentArtwork))}`
                    : 'Not installed'
                } → v${formatAppVersion(display(pinnedArtwork))}`
              : 'Not connected'}
          </div>
          <div className={styles.componentRelease}>
            Separately pinned, verified component; installed by the MV API
            updater
          </div>
        </div>
        <div className={styles.componentRight}>
          <div className={styles.componentActions}>
            {pendingUpdate?.product === 'artwork' ? (
              <span role="status" className={styles.componentJobStatus}>
                Updating MVArtwork · verifying installed version…
              </span>
            ) : (
              !newPoster &&
              (posterInstalled || !pinnedArtwork || !connected) && (
                <span role="status" className={styles.successText}>
                  {!connected
                    ? 'Checking…'
                    : checking
                    ? 'Checking…'
                    : artworkRelease.error
                    ? 'Release verification unavailable'
                    : !posterInstalled
                    ? 'Not installed'
                    : 'Up to date'}
                </span>
              )
            )}
            {connected && newPoster && (
              <span role="status" className={styles.availableText}>
                Update available
              </span>
            )}
            {connected &&
              !posterInstalled &&
              pinnedArtwork &&
              !artworkRelease.error && (
                <span role="status" className={styles.availableText}>
                  Install available
                </span>
              )}
            <button
              type="button"
              className={styles.secondaryButton}
              aria-expanded={expandedChangelog === 'artwork'}
              onClick={() =>
                setExpandedChangelog(
                  expandedChangelog === 'artwork' ? null : 'artwork'
                )
              }
            >
              {expandedChangelog === 'artwork' ? 'Hide changelog' : 'Changelog'}
            </button>
            {connected &&
              !posterInstalled &&
              pinnedArtwork &&
              !artworkRelease.error && (
                <button
                  type="button"
                  className={styles.secondaryButton}
                  disabled={active}
                  onClick={() => install('artwork/install')}
                >
                  Install MVArtwork
                </button>
              )}
            {connected && newPoster && (
              <button
                type="button"
                className={styles.secondaryButton}
                disabled={active}
                onClick={() => install('artwork/upgrade')}
              >
                Update verified MVArtwork
              </button>
            )}
          </div>
        </div>
        {expandedChangelog === 'artwork' && (
          <div
            className={styles.changelogContent}
            aria-label="MVArtwork changelog"
          >
            {artworkReleases.length ? (
              artworkReleases.map((release, index) => (
                <div
                  key={String(release.version || index)}
                  className={styles.changelogEntry}
                >
                  <strong>{`v${display(release.version)}`}</strong>
                  <p>
                    {display(
                      release.notes || 'See official GitHub release notes.'
                    )}
                  </p>
                </div>
              ))
            ) : (
              <p>Release notes are temporarily unavailable.</p>
            )}
            <a
              href="https://github.com/zemerdon/mvartwork/releases"
              target="_blank"
              rel="noreferrer"
            >
              Official MVArtwork release history
            </a>
          </div>
        )}
        {posterJob.running === true && (
          <p role="status" className={styles.componentJobStatus}>
            MVArtwork {display(posterJob.operation)}: {display(posterJob.stage)}
          </p>
        )}
        {showArtworkCompletion &&
          posterJob.running === false &&
          posterJob.success === true &&
          typeof posterJob.finishedUtc === 'string' && (
            <p role="status" className={styles.componentJobSuccess}>
              MVArtwork {display(posterJob.operation)} completed successfully.
            </p>
          )}
        {posterJob.running === false &&
          posterJob.success === false &&
          Boolean(posterJob.error) && (
            <p role="alert" className={styles.componentJobError}>
              MVArtwork {display(posterJob.operation)} failed:{' '}
              {display(posterJob.error)}
            </p>
          )}
      </div>
      {message && (
        <p
          role={messageError ? 'alert' : 'status'}
          className={
            messageError ? styles.externalWarning : styles.externalInfo
          }
        >
          {message}
        </p>
      )}
    </>
  );
}

export default MvApiComponents;
