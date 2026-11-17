/* eslint-disable react/jsx-no-bind, no-nested-ternary -- Separate verified component controls use scoped handlers. */
import React, { useCallback, useEffect, useRef, useState } from 'react';
import { apiGet, apiPost, asObject, display } from 'MvApi/apiClient';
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

function MvApiComponents() {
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
  const [busy, setBusy] = useState(false);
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
      setApi(value(versionResult[0]));
      setControl(updaterControl);
      setArtwork(value(poster));
      setArtworkRelease(value(posterVersions));
      setJob(value(posterJob));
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
    return () => window.clearInterval(timer);
  }, [refresh]);

  async function install(path: string, payload: Record<string, unknown> = {}) {
    setBusy(true);
    setMessage('');

    try {
      await apiPost(path, payload);
      setMessage(
        'Independent updater accepted the request. Check component status after it completes.'
      );
      await refresh();
    } catch {
      setMessage(
        'Updater rejected the request or is unavailable. No successful installation was confirmed.'
      );
    } finally {
      setBusy(false);
    }
  }

  const apiUpdate = api.updateAvailable === true && !api.error;
  const apiVersion = String(api.installedVersion || '');
  const latestApi = String(api.latestVersion || '');
  const apiJob = asObject(control.job);
  const posterJob = asObject(job.job);
  const active =
    busy ||
    apiJob.running === true ||
    posterJob.running === true ||
    job.running === true;
  const posterInstalled = artwork.installed === true;
  const currentArtwork = String(artwork.version || '');
  const pinnedArtwork = String(artworkRelease.pinnedVersion || '');
  const newPoster =
    posterInstalled && compareVersions(pinnedArtwork, currentArtwork) > 0;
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
          <strong className={styles.componentTitle}>Media Vision API</strong>
          <div className={styles.componentVersion}>
            {connected
              ? `v${display(apiVersion)} → v${display(latestApi)}`
              : 'Not connected'}
          </div>
          <div className={styles.componentRelease}>
            Independent Stable release · Separate updater
          </div>
        </div>
        <div className={styles.componentRight}>
          <div
            className={apiUpdate ? styles.availableText : styles.successText}
          >
            {!connected
              ? 'Disconnected — configure MV API from its sidebar'
              : api.error
              ? 'Release check unavailable'
              : apiUpdate
              ? 'Update available'
              : 'Up to date'}
          </div>
          <div className={styles.componentActions}>
            <button
              type="button"
              className={styles.secondaryButton}
              disabled={checking || active}
              onClick={() => refresh()}
            >
              {checking ? 'Checking…' : 'Check MV API'}
            </button>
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
          <strong className={styles.componentTitle}>MVArtwork</strong>
          <div className={styles.componentVersion}>
            {connected
              ? `${
                  posterInstalled
                    ? `v${display(currentArtwork)}`
                    : 'Not installed'
                } → v${display(pinnedArtwork)}`
              : 'Not connected'}
          </div>
          <div className={styles.componentRelease}>
            Separately pinned, verified component; installed by the MV API
            updater
          </div>
        </div>
        <div className={styles.componentRight}>
          <div
            className={newPoster ? styles.availableText : styles.successText}
          >
            {!connected
              ? 'Disconnected'
              : artworkRelease.error
              ? 'Release verification unavailable'
              : !posterInstalled
              ? 'Not installed'
              : newPoster
              ? 'Verified update available'
              : 'Up to date'}
          </div>
          <div className={styles.componentActions}>
            <button
              type="button"
              className={styles.secondaryButton}
              disabled={checking || active}
              onClick={() => refresh()}
            >
              Check MVArtwork
            </button>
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
            {connected && !posterInstalled && pinnedArtwork && (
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
            {connected && posterInstalled && (
              <button
                type="button"
                className={styles.secondaryButton}
                disabled={active}
                onClick={() => {
                  if (
                    window.confirm('Reinstall the pinned MVArtwork component?')
                  ) {
                    install('artwork/reinstall');
                  }
                }}
              >
                Reinstall MVArtwork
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
        {Boolean(job.running) && <p>MVArtwork update: {display(job.stage)}</p>}
        {Boolean(job.error) && <p>{display(job.error)}</p>}
      </div>
      {message && (
        <p role="status" className={styles.externalWarning}>
          {message}
        </p>
      )}
    </>
  );
}

export default MvApiComponents;
