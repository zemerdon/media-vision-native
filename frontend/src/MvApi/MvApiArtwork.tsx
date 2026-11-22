/* eslint-disable react/jsx-no-bind, no-nested-ternary -- Dynamic artwork rows use item-specific controls. */
import React, { useCallback, useEffect, useRef, useState } from 'react';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import {
  apiGet,
  apiPost,
  asObject,
  asObjects,
  bytes,
  display,
  getConnection,
  JsonRecord,
} from './apiClient';
import styles from './MvApiPage.css';

import 'Components/NeonAction.css';

export default function MvApiArtwork() {
  const [status, setStatus] = useState<JsonRecord>({});
  const [initialLoading, setInitialLoading] = useState(true);
  const [statusUnavailable, setStatusUnavailable] = useState(false);
  const [hasLiveActivity, setHasLiveActivity] = useState(false);
  const [job, setJob] = useState<JsonRecord>({});
  const [library, setLibrary] = useState<JsonRecord>({});
  const [stalePreview, setStalePreview] = useState<JsonRecord>({});
  const [staleError, setStaleError] = useState('');
  const [items, setItems] = useState<JsonRecord>({});
  const [activity, setActivity] = useState<JsonRecord>({});
  // Live headline polling must not truncate the longer activity history list.
  const [liveSnapshot, setLiveSnapshot] = useState<JsonRecord>({});
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState('');
  const [manager, setManager] = useState('series');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(50);
  const [standaloneUrl, setStandaloneUrl] = useState('');
  const syncPanel = useRef<HTMLDetailsElement>(null);
  const syncPollBusy = useRef(false);
  const syncObserved = useRef('');
  const syncPendingRequest = useRef(0);
  const [syncLog, setSyncLog] = useState<string[]>([]);
  const [syncMessage, setSyncMessage] = useState('');
  const [syncWaiting, setSyncWaiting] = useState(false);
  const recordSyncEvent = useCallback((text: string) => {
    setSyncLog((rows) =>
      [`${new Date().toLocaleTimeString()} · ${text}`, ...rows].slice(0, 40)
    );
  }, []);
  const recordSyncStatus = useCallback(
    (state: JsonRecord) => {
      const request = Number(state.requestId || 0);
      const counts = asObject(state.snapshots);
      const complete = asObject(state.completed);
      const requested = asObject(state.requested);
      const progress = asObject(state.progress);
      const seriesAck = Number(complete.series || 0);
      const movieAck = Number(complete.movie || 0);
      const seriesRequest = Number(requested.series ?? request);
      const movieRequest = Number(requested.movie ?? request);
      const seriesProgress = asObject(progress.series);
      const movieProgress = asObject(progress.movie);
      const seriesCount = Number(counts.series || 0);
      const movieCount = Number(counts.movie || 0);
      const key = [
        request,
        seriesRequest,
        movieRequest,
        seriesAck,
        movieAck,
        seriesCount,
        movieCount,
        seriesProgress.state,
        movieProgress.state,
        seriesProgress.processed,
        movieProgress.processed,
      ].join('|');

      if (key !== syncObserved.current) {
        syncObserved.current = key;
        recordSyncEvent(
          `Request #${request} · Series ${seriesCount.toLocaleString()} · Movies ${movieCount.toLocaleString()} · Series completed #${seriesAck} · Movies completed #${movieAck}`
        );
      }

      const terminal = (value: JsonRecord) =>
        ['failed', 'cancelled'].includes(String(value.state || ''));
      const pending =
        (seriesRequest > seriesAck && !terminal(seriesProgress)) ||
        (movieRequest > movieAck && !terminal(movieProgress));
      setSyncWaiting(pending);

      if (
        syncPendingRequest.current &&
        request >= syncPendingRequest.current &&
        !pending
      ) {
        recordSyncEvent(
          `Request #${request} finished; inspect each manager result.`
        );
        syncPendingRequest.current = 0;
      }
    },
    [recordSyncEvent]
  );
  const [entity, setEntity] = useState('all');
  const [filter, setFilter] = useState('all');
  const [selected, setSelected] = useState<JsonRecord | null>(null);
  const [posterUrl, setPosterUrl] = useState('');
  const [choiceTerm, setChoiceTerm] = useState('');
  const [choices, setChoices] = useState<JsonRecord[]>([]);

  const refresh = useCallback(async () => {
    try {
      const state = await apiGet('artwork/status');
      const [task, sync, preview, live] = await Promise.allSettled([
        apiGet('artwork/job'),
        apiGet('artwork/library/status'),
        apiGet('artwork/library/stale'),
        apiGet('artwork/activity?limit=12'),
      ]);
      setStatus(state);
      setStatusUnavailable(false);
      setJob(task.status === 'fulfilled' ? task.value : {});

      if (live.status === 'fulfilled') {
        setLiveSnapshot(live.value);
        setHasLiveActivity(
          Array.isArray(live.value.jobs) || Array.isArray(live.value.active)
        );
      } else {
        setHasLiveActivity(false);
      }

      if (sync.status === 'fulfilled') {
        setLibrary(sync.value);
        recordSyncStatus(sync.value);
      }

      if (preview.status === 'fulfilled') {
        setStalePreview(preview.value);
        setStaleError('');
      } else {
        setStaleError(
          'Stale preview unavailable until the API and MVArtwork support this feature.'
        );
      }

      setMessage('');
      return true;
    } catch {
      setStatusUnavailable(true);
      setMessage('MVArtwork status is unavailable.');
      return false;
    } finally {
      setInitialLoading(false);
    }
  }, [recordSyncStatus]);

  const refreshLibrary = useCallback(async () => {
    try {
      const query = new URLSearchParams({
        manager,
        entity,
        status: filter,
        limit: String(pageSize),
        offset: String((page - 1) * pageSize),
        search,
      });
      const entries = await apiGet(`artwork/items?${query.toString()}`);
      const events = await apiGet('artwork/activity?limit=100').catch(
        () => ({})
      );
      setItems(entries);
      setActivity(events);
      const live = asObject(events);
      setLiveSnapshot(live);
      setHasLiveActivity(
        Array.isArray(live.jobs) || Array.isArray(live.active)
      );
    } catch {
      setMessage('Could not retrieve artwork catalogue or activity.');
    }
  }, [manager, entity, filter, page, pageSize, search]);

  useEffect(() => {
    refresh().catch(() => undefined);
  }, [refresh]);
  const refreshSync = useCallback(async () => {
    if (syncPollBusy.current) return;
    syncPollBusy.current = true;

    try {
      const [state, preview] = await Promise.all([
        apiGet('artwork/library/status'),
        apiGet('artwork/library/stale').catch(() => null),
      ]);
      setLibrary(state);
      recordSyncStatus(state);

      if (preview) {
        setStalePreview(preview);
        setStaleError('');
      } else {
        setStalePreview({});
        setStaleError(
          'Stale artwork preview unavailable. Update the standalone API and MVArtwork components.'
        );
      }

      setSyncMessage('');
    } catch {
      setSyncMessage(
        'Unable to read live sync status; retrying while this section is open.'
      );
    } finally {
      syncPollBusy.current = false;
    }
  }, [recordSyncStatus]);

  useEffect(() => {
    let disposed = false;
    let inFlight = false;

    const pollActivity = async () => {
      if (disposed || inFlight || document.visibilityState !== 'visible')
        return;
      inFlight = true;

      try {
        const [liveStatus, liveActivity, liveLibrary] =
          await Promise.allSettled([
            apiGet('artwork/status'),
            apiGet('artwork/activity?limit=12'),
            apiGet('artwork/library/status'),
          ]);
        if (disposed) return;

        if (liveStatus.status === 'fulfilled') {
          setStatus(liveStatus.value);
          setStatusUnavailable(false);
        }

        if (liveActivity.status === 'fulfilled') {
          setLiveSnapshot(liveActivity.value);
          setHasLiveActivity(
            Array.isArray(liveActivity.value.jobs) ||
              Array.isArray(liveActivity.value.active)
          );
        } else {
          setHasLiveActivity(false);
        }

        if (liveLibrary.status === 'fulfilled') {
          setLibrary(liveLibrary.value);
          recordSyncStatus(liveLibrary.value);
        }
      } finally {
        inFlight = false;
      }
    };

    const timer = window.setInterval(() => {
      pollActivity().catch(() => undefined);
    }, 5000);

    return () => {
      disposed = true;
      window.clearInterval(timer);
    };
  }, [recordSyncStatus]);

  useEffect(() => {
    const timer = window.setInterval(() => {
      if (
        (syncPanel.current?.open || syncPendingRequest.current > 0) &&
        document.visibilityState === 'visible'
      ) {
        refreshSync().catch(() => undefined);
      }
    }, 3500);
    return () => window.clearInterval(timer);
  }, [refreshSync]);

  const requestSync = async (scope: 'all' | 'series' | 'movie') => {
    if (busy) return;
    setBusy(true);
    setSyncMessage(
      scope === 'all'
        ? 'Requesting independent Series and Movies snapshots…'
        : scope === 'series'
        ? 'Requesting Series and Seasons snapshot…'
        : 'Requesting Movie snapshot…'
    );
    if (syncPanel.current) syncPanel.current.open = true;

    try {
      const response = await apiPost('artwork/library/request', {
        manager: scope,
      });
      const request = Number(response.requestId || 0);
      if (request > 0) syncPendingRequest.current = request;
      recordSyncEvent(
        `Manual ${scope} sync request #${request} accepted by MV API.`
      );
      setSyncMessage('Waiting for requested manager snapshots.');
      await refreshSync();
    } catch {
      setSyncMessage('Library sync request failed; no sync was confirmed.');
      recordSyncEvent('Manual sync request failed or service unreachable.');
    } finally {
      setBusy(false);
    }
  };

  const stopSync = async () => {
    if (busy) return;
    setBusy(true);
    setSyncMessage('Requesting safe cancellation of active library sync…');

    try {
      await apiPost('artwork/library/stop', {});
      recordSyncEvent('Stop requested; completed snapshots remain protected.');
      await refreshSync();
      setSyncMessage(
        'Cancellation requested. Waiting for Media Vision to acknowledge.'
      );
    } catch {
      setSyncMessage(
        'Stop Sync request failed; the worker may still be running.'
      );
    } finally {
      setBusy(false);
    }
  };

  useEffect(() => {
    getConnection()
      .then((connection) => setStandaloneUrl(connection.adminUrl))
      .catch(() => setStandaloneUrl(''));
  }, []);
  useEffect(() => {
    if (status.controlsEnabled) refreshLibrary().catch(() => undefined);
  }, [status.controlsEnabled, refreshLibrary]);

  async function action(path: string, payload: JsonRecord = {}) {
    if (busy) return;
    setBusy(true);

    try {
      await apiPost(path, payload);
      const statusUpdated = await refresh();
      await refreshLibrary();
      setMessage(
        statusUpdated
          ? 'MVArtwork operation accepted.'
          : 'MVArtwork accepted the operation, but current status is unavailable.'
      );
    } catch {
      setMessage('MVArtwork operation failed. Check the API component status.');
    } finally {
      setBusy(false);
    }
  }

  const ready = status.controlsEnabled === true && status.healthy === true;
  const rows = asObjects(items.items || items.records || items.entries);
  const events = asObjects(
    activity.events || activity.items || activity.recent
  );
  const states = asObjects(status.byManager);
  const sync = asObject(library);
  const working = busy || job.running === true;
  const posterCount = (managerType: string, field: string) =>
    ready
      ? Number(
          asObject(states.find((entry) => entry.manager === managerType))[
            field
          ] || 0
        ).toLocaleString()
      : '—';
  // Only report activity that the independent API actually returned.
  // /artwork/job is an INSTALLER job, never evidence of poster transfers.
  const liveJobs = asObjects(liveSnapshot.jobs);
  const activeDownloads = Math.max(
    asObjects(liveSnapshot.active).length,
    liveJobs
      .filter((row) => row.state === 'running')
      .reduce((total, row) => total + Number(row.count || 0), 0)
  );
  const queuedDownloads = liveJobs
    .filter((row) => row.state === 'pending' || row.state === 'retry')
    .reduce((total, row) => total + Number(row.count || 0), 0);
  const operationalStatus = initialLoading
    ? 'Checking MVArtwork…'
    : statusUnavailable
    ? 'Unavailable · MVArtwork status could not be retrieved'
    : !status.installed
    ? 'Not installed'
    : !ready
    ? display(status.reason || 'Unavailable · Service not ready')
    : syncWaiting
    ? 'Synchronising library · awaiting independent manager acknowledgements'
    : job.running === true
    ? 'MVArtwork component update in progress'
    : activeDownloads > 0
    ? `Downloading posters · ${activeDownloads.toLocaleString()} active`
    : status.paused === true
    ? `Paused · ${queuedDownloads.toLocaleString()} posters queued`
    : hasLiveActivity && queuedDownloads > 0
    ? `Ready · ${queuedDownloads.toLocaleString()} posters queued`
    : hasLiveActivity
    ? 'Ready · No active poster downloads'
    : 'Ready · Live download activity unavailable';

  const artworkStats = [
    ['Series + Season posters', posterCount('series', 'cached')],
    ['Movie posters', posterCount('movie', 'cached')],
    ['Series + Seasons missing', posterCount('series', 'missing')],
    ['Movies missing', posterCount('movie', 'missing')],
    ['Storage used', ready ? bytes(status.storageBytes) : '—'],
  ];

  const artworkKey = (entry: JsonRecord) =>
    [entry.manager, entry.entity, entry.library_id, entry.season].join('|');
  const selectedKey = selected ? artworkKey(selected) : '';

  const selectArtwork = (entry: JsonRecord) => {
    setSelected((previous) =>
      previous && artworkKey(previous) === artworkKey(entry) ? null : entry
    );
    setChoiceTerm(String(entry.title || ''));
    setChoices([]);
    setPosterUrl('');
  };

  const payload = (entry: JsonRecord) => ({
    manager: String(entry.manager || ''),
    entity: String(entry.entity || ''),
    library_id: String(entry.library_id || ''),
    season: Number(entry.season ?? -1),
  });

  const findChoices = async () => {
    if (!selected) return;

    try {
      const searchQuery = new URLSearchParams({
        manager: String(selected.manager || ''),
        entity: String(selected.entity || ''),
        season: String(selected.season ?? -1),
        search: choiceTerm,
        limit: '20',
      });
      const result = await apiGet(`artwork/choices?${searchQuery.toString()}`);
      setChoices(
        asObjects(result.items).filter(
          (entry) =>
            String(entry.library_id) !== String(selected.library_id) ||
            String(entry.manager) !== String(selected.manager) ||
            String(entry.entity) !== String(selected.entity) ||
            Number(entry.season) !== Number(selected.season)
        )
      );
    } catch {
      setMessage('Unable to load cached poster choices.');
    }
  };

  return (
    <>
      <section className={styles.card}>
        <div className={styles.splitTitle}>
          <div>
            <h2>Artwork manager · mvartwork</h2>
            <p>
              An optional library-driven poster cache for Series, Seasons and
              Movies, independently managed from IMDb metadata.
            </p>
          </div>
          <span className={styles.productBadge}>
            {initialLoading
              ? 'Checking…'
              : statusUnavailable
              ? 'Unavailable'
              : status.installed
              ? ready
                ? status.paused
                  ? 'Paused'
                  : 'Running'
                : 'Unavailable'
              : 'Not installed'}
          </span>
        </div>
        <p className={`${styles.hint} ${styles.artworkDescription}`}>
          Component installation, updates and events are managed under System →
          Updates. Poster downloads and title management are here.
        </p>
        <div className={styles.jobstate} role="status" aria-live="polite">
          {initialLoading && (
            <span className={styles.refreshSpinner} aria-hidden="true" />
          )}
          {operationalStatus}
        </div>
        <div className={styles.artworkGrid}>
          {artworkStats.map(([label, value]) => (
            <article key={label} className={styles.stat}>
              <small>{label}</small>
              <strong>{value}</strong>
            </article>
          ))}
        </div>
      </section>
      <details
        ref={syncPanel}
        className={`${styles.card} ${styles.artworkSection}`}
        onToggle={() => {
          if (syncPanel.current?.open) refreshSync().catch(() => undefined);
        }}
      >
        <summary>
          <strong>Library synchronisation</strong>
        </summary>
        <p className={styles.hint}>
          Refresh registered Series, Seasons and Movies from Media Vision.
          Deleted entries are cleaned only after a complete verified sync.
        </p>
        <div className={styles.actions}>
          <button
            className="mv-neon-action"
            type="button"
            disabled={!ready || working}
            onClick={() => requestSync('all')}
          >
            Sync Library
          </button>
          <button
            className="mv-neon-action"
            type="button"
            disabled={!ready || working}
            onClick={() => requestSync('series')}
          >
            Sync Series
          </button>
          <button
            className="mv-neon-action"
            type="button"
            disabled={!ready || working}
            onClick={() => requestSync('movie')}
          >
            Sync Movies
          </button>
          <button
            className={styles.syncStop}
            type="button"
            disabled={!ready || working}
            onClick={stopSync}
          >
            Stop Sync
          </button>
          <div className={styles.syncToggleGroup}>
            <div>
              <strong>Automatic Library Sync</strong>
              <span>
                {sync.autoSync === true
                  ? 'Synchronize every 15 minutes'
                  : 'Periodic synchronization disabled'}
              </span>
            </div>
            <button
              type="button"
              role="switch"
              aria-label="Automatic Library Sync"
              aria-checked={sync.autoSync === true}
              disabled={!ready || working}
              className={`${styles.syncToggle} ${
                sync.autoSync === true
                  ? styles.syncToggleEnabled
                  : styles.syncToggleDisabled
              }`}
              onClick={() =>
                action('artwork/library/options', {
                  enabled: sync.autoSync !== true,
                })
              }
            >
              <span className={styles.syncToggleKnob} />
              <span className={styles.syncToggleText}>
                {sync.autoSync === true ? 'ON' : 'OFF'}
              </span>
            </button>
          </div>
          <button
            className={styles.secondary}
            type="button"
            disabled={
              !ready ||
              working ||
              stalePreview.complete !== true ||
              (['series', 'movie'] as const).some(
                (name) =>
                  asObject(asObject(stalePreview.byManager)[name])
                    .cleanupGuardPassed === false
              )
            }
            onClick={() => action('artwork/library/remove-stale')}
          >
            Remove Stale Artwork
          </button>
        </div>
        <div className={styles.syncActivity}>
          <div className={styles.splitTitle}>
            <strong>Live library sync activity</strong>
            <span role="status">
              {Number(sync.requestId || 0) > 0
                ? `Request #${display(sync.requestId)}${
                    syncWaiting
                      ? ' · awaiting manager snapshots'
                      : ' · acknowledged by both managers'
                  }`
                : 'No sync request on record'}
            </span>
          </div>
          <div className={styles.syncManagers}>
            {(['series', 'movie'] as const).map((name) => {
              const count = Number(asObject(sync.snapshots)[name] || 0);
              const progress = asObject(asObject(sync.progress)[name]);
              const state = String(progress.state || '');
              const isActive = state === 'running' || state === 'stopping';
              const processed = Math.max(0, Number(progress.processed || 0));
              const total = Math.max(0, Number(progress.total || 0));
              const percent =
                total > 0
                  ? Math.min(100, Math.floor((processed / total) * 100))
                  : null;
              const startedAt = Date.parse(String(progress.startedAt || ''));
              const elapsed = Number.isFinite(startedAt)
                ? Math.max(0, Math.floor((Date.now() - startedAt) / 1000))
                : 0;
              const remaining =
                processed > 0 && total > processed
                  ? Math.ceil((elapsed / processed) * (total - processed))
                  : null;
              const formatElapsed = (seconds: number) =>
                `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(
                  2,
                  '0'
                )}`;
              const ack = Number(asObject(sync.completed)[name] || 0);
              const request = Number(
                asObject(sync.requested)[name] ?? sync.requestId ?? 0
              );
              return (
                <div
                  key={name}
                  className={isActive ? styles.syncProgressActive : undefined}
                >
                  <div className={styles.syncProgressHeader}>
                    {isActive && (
                      <LoadingIndicator
                        className={styles.syncLoading}
                        size={34}
                      />
                    )}
                    <div>
                      <strong>
                        {name === 'series' ? 'Series + Seasons' : 'Movies'}
                      </strong>
                      <span>
                        {display(
                          progress.stage ||
                            (state === 'queued'
                              ? 'Waiting for Media Vision'
                              : state === 'complete'
                              ? 'Verified snapshot complete'
                              : state === 'failed'
                              ? 'Synchronization failed'
                              : 'Last verified snapshot')
                        )}
                      </span>
                    </div>
                    <strong className={styles.syncPercent}>
                      {percent == null
                        ? state === 'queued'
                          ? 'Queued'
                          : '—'
                        : `${String(percent)}%`}
                    </strong>
                  </div>
                  <div
                    className={styles.syncProgressTrack}
                    role={total > 0 ? 'progressbar' : undefined}
                    aria-label={
                      name === 'series'
                        ? 'Series and Seasons sync'
                        : 'Movies sync'
                    }
                    aria-valuemin={total > 0 ? 0 : undefined}
                    aria-valuemax={total > 0 ? total : undefined}
                    aria-valuenow={total > 0 ? processed : undefined}
                  >
                    {total > 0 && (
                      <div
                        className={styles.syncProgressFill}
                        style={{ width: `${String(percent || 0)}%` }}
                      />
                    )}
                  </div>
                  <div className={styles.syncProgressMetrics}>
                    <span>
                      {total > 0
                        ? `${processed.toLocaleString()} / ${total.toLocaleString()} registered`
                        : `${count.toLocaleString()} last verified entries`}
                    </span>
                    {Number.isFinite(startedAt) && (
                      <span>Elapsed: {formatElapsed(elapsed)}</span>
                    )}
                  </div>
                  <div className={styles.syncProgressMetrics}>
                    <span>
                      {state === 'failed'
                        ? 'Sync failed'
                        : state === 'cancelled'
                        ? 'Cancelled'
                        : request > 0 && ack >= request
                        ? 'Snapshot acknowledged'
                        : state === 'running'
                        ? 'Synchronizing'
                        : state === 'stopping'
                        ? 'Stopping…'
                        : state === 'queued'
                        ? 'Queued'
                        : 'Awaiting snapshot'}
                      {request > 0 ? ` · request #${request}` : ''}
                    </span>
                    {isActive && remaining != null && processed > 2 && (
                      <span>ETA: ~{formatElapsed(remaining)}</span>
                    )}
                  </div>
                  {asObject(asObject(sync.changes)[name]).current !==
                    undefined && (
                    <span>
                      {Number(
                        asObject(asObject(sync.changes)[name]).added || 0
                      ).toLocaleString()}{' '}
                      added ·{' '}
                      {Number(
                        asObject(asObject(sync.changes)[name]).removed || 0
                      ).toLocaleString()}{' '}
                      removed ·{' '}
                      {Number(
                        asObject(asObject(sync.changes)[name]).unchanged || 0
                      ).toLocaleString()}{' '}
                      unchanged in last verified snapshot
                    </span>
                  )}
                </div>
              );
            })}
          </div>
          {syncMessage && <p role="status">{syncMessage}</p>}
          <details className={styles.nestedCard}>
            <summary>
              <strong>Stale artwork preview</strong>
              {' · '}
              {stalePreview.complete === true
                ? `${Number(
                    stalePreview.staleTotal || 0
                  ).toLocaleString()} potentially stale entries`
                : 'Awaiting complete verified Series and Movies snapshots'}
            </summary>
            <p className={styles.hint}>
              Read-only database comparison. No artwork is removed by opening
              this preview. Each manager is assessed only after its own
              complete, recent snapshot.
            </p>
            {staleError && <p role="status">{staleError}</p>}
            <div className={styles.staleManagers}>
              {(['series', 'movie'] as const).map((name) => {
                const view = asObject(asObject(stalePreview.byManager)[name]);
                const entries = asObjects(view.items);
                return (
                  <div key={name} className={styles.staleGroup}>
                    <strong>
                      {name === 'series' ? 'Series / Seasons' : 'Movies'}
                    </strong>
                    <span>
                      {' '}
                      ·{' '}
                      {view.state === 'complete'
                        ? `${Number(
                            view.staleCount || 0
                          ).toLocaleString()} stale`
                        : 'Awaiting snapshot'}
                    </span>
                    {view.cleanupGuardPassed === false && (
                      <p role="status">
                        Cleanup safety limit exceeded — verify the library
                        snapshot.
                      </p>
                    )}
                    {entries.length > 0 && (
                      <ul>
                        {entries.map((item, index) => (
                          <li key={index}>
                            {display(item.title)} · {display(item.entity)} · ID{' '}
                            {display(item.libraryId)}
                            {Number(item.season) >= 0
                              ? ` · Season ${item.season}`
                              : ''}
                          </li>
                        ))}
                      </ul>
                    )}
                    {view.truncated === true && (
                      <p>Showing the first 100 stale entries.</p>
                    )}
                    {view.state === 'complete' && entries.length === 0 && (
                      <p>No stale entries detected.</p>
                    )}
                  </div>
                );
              })}
            </div>
          </details>
          <div className={styles.syncActivityLog} role="log" aria-live="polite">
            {syncLog.length > 0 ? (
              syncLog.map((event, i) => <div key={i}>{event}</div>)
            ) : (
              <div>Open this section to view server-confirmed sync status.</div>
            )}
          </div>
          <p className={styles.hint}>
            Shows actual server request IDs, independent Series and Movies
            acknowledgements and registered snapshot counts. The API does not
            report per-title transfer progress or elapsed percentages.
          </p>
        </div>
      </details>
      <details className={`${styles.card} ${styles.artworkSection}`}>
        <summary>
          <strong>Download and repair</strong>
        </summary>
        <p className={`${styles.hint} ${styles.artworkDescription}`}>
          Only artwork for registered Media Vision library titles is downloaded.
          No full TVDB catalogue mirror.
        </p>
        <div className={styles.actions}>
          <button
            type="button"
            disabled={!ready || working}
            onClick={() => action('artwork/scan')}
          >
            Scan missing posters
          </button>
          <button
            className={styles.secondary}
            type="button"
            disabled={!ready || working}
            onClick={() =>
              action(status.paused ? 'artwork/resume' : 'artwork/pause')
            }
          >
            {status.paused ? 'Resume downloads' : 'Pause downloads'}
          </button>
          <button
            className={styles.secondary}
            type="button"
            disabled={busy}
            onClick={refresh}
          >
            Refresh
          </button>
        </div>
        <details className={styles.nestedCard} open={true}>
          <summary>Live download activity ({events.length})</summary>
          <div className={styles.jobstate}>
            {job.running ? 'Download running' : 'No active downloads'} ·{' '}
            {display(job.stage)}
          </div>
          <div className={styles.scroll}>
            {events.map((event, i) => (
              <p key={i}>
                {display(event.timeUtc || event.timestamp)} ·
                {display(event.action || event.type)} ·{' '}
                {display(event.message || event.status)}
              </p>
            ))}
          </div>
        </details>
        <div className={styles.catalogue}>
          <h3>Registered artwork</h3>
          <div className={styles.artworkFilterGrid}>
            <div className={styles.artworkFilterField}>
              <label htmlFor="mvArtworkManager">Library</label>
              <select
                id="mvArtworkManager"
                value={manager}
                onChange={(event) => {
                  setManager(event.target.value);
                  setEntity('all');
                  setSelected(null);
                  setPage(1);
                }}
              >
                <option value="series">Series</option>
                <option value="movie">Movies</option>
              </select>
            </div>
            <div className={styles.artworkFilterField}>
              <label htmlFor="mvArtworkType">Type</label>
              <select
                id="mvArtworkType"
                aria-label="Artwork type"
                value={entity}
                onChange={(event) => {
                  setEntity(event.target.value);
                  setPage(1);
                }}
              >
                <option value="all">All types</option>
                <option value={manager}>
                  {manager === 'series' ? 'Series' : 'Movies'}
                </option>
                {manager === 'series' && (
                  <option value="season">Seasons</option>
                )}
              </select>
            </div>
            <div className={styles.artworkFilterField}>
              <label htmlFor="mvArtworkFilter">Status</label>
              <select
                id="mvArtworkFilter"
                aria-label="Artwork status"
                value={filter}
                onChange={(event) => {
                  setFilter(event.target.value);
                  setPage(1);
                }}
              >
                <option value="all">All records</option>
                <option value="cached">Cached</option>
                <option value="missing">Missing</option>
                <option value="failed">Failed</option>
                <option value="locked">Locked</option>
              </select>
            </div>
            <div className={styles.artworkFilterField}>
              <label htmlFor="mvArtworkSearch">Find a title or ID</label>
              <input
                id="mvArtworkSearch"
                aria-label="Search artwork"
                placeholder="Title or ID"
                value={search}
                onChange={(event) => {
                  setSearch(event.target.value);
                  setPage(1);
                }}
              />
            </div>
            <div className={styles.artworkFilterField}>
              <label htmlFor="mvArtworkRows">Rows</label>
              <select
                id="mvArtworkRows"
                value={pageSize}
                onChange={(event) => {
                  setPageSize(Number(event.target.value));
                  setPage(1);
                }}
              >
                <option value={25}>25</option>
                <option value={50}>50</option>
                <option value={100}>100</option>
              </select>
            </div>
            <div className={styles.artworkFilterAction}>
              <button
                type="button"
                disabled={!ready}
                onClick={() => refreshLibrary()}
              >
                Search
              </button>
            </div>
          </div>
          <div className={styles.tableWrap}>
            <table className={`${styles.table} ${styles.artworkTable}`}>
              <thead>
                <tr>
                  <th>Title / ID</th>
                  <th>Type</th>
                  <th>Status</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((item, i) => {
                  const isSelected = selectedKey === artworkKey(item);
                  return (
                    <React.Fragment key={artworkKey(item) || i}>
                      <tr
                        className={
                          isSelected ? styles.artworkSelectedRow : undefined
                        }
                      >
                        <td>
                          {display(
                            item.title || item.library_id || item.libraryId
                          )}
                        </td>
                        <td>{display(item.entity || item.type)}</td>
                        <td>
                          {item.sha256
                            ? item.pinned
                              ? 'Cached · Locked'
                              : 'Cached'
                            : item.error
                            ? 'Failed'
                            : 'Missing'}
                        </td>
                        <td>
                          <button
                            className={styles.artworkSelectButton}
                            aria-expanded={isSelected}
                            type="button"
                            disabled={!ready}
                            onClick={() => selectArtwork(item)}
                          >
                            <span
                              className={
                                isSelected
                                  ? styles.artworkArrowExpanded
                                  : styles.artworkArrow
                              }
                              aria-hidden="true"
                            >
                              ▸
                            </span>
                            {isSelected ? 'Close' : 'Select'}
                          </button>
                        </td>
                      </tr>
                      {isSelected && selected && (
                        <tr className={styles.artworkInlineRow}>
                          <td colSpan={4}>
                            <div className={styles.artworkInlinePanel}>
                              <div className={styles.artworkInlineHeading}>
                                <strong>
                                  Poster for{' '}
                                  {display(
                                    selected.title || selected.library_id
                                  )}
                                </strong>
                                <span>
                                  {display(selected.entity)} · #
                                  {display(selected.library_id)}
                                </span>
                              </div>
                              <div className={styles.artworkInlineControls}>
                                <input
                                  aria-label="Find cached poster"
                                  value={choiceTerm}
                                  onChange={(event) =>
                                    setChoiceTerm(event.target.value)
                                  }
                                />
                                <button
                                  type="button"
                                  disabled={working}
                                  onClick={findChoices}
                                >
                                  Find cached posters
                                </button>
                                <input
                                  type="url"
                                  aria-label="Approved poster URL"
                                  value={posterUrl}
                                  placeholder="Official HTTPS TVDB/TMDB image URL"
                                  onChange={(event) =>
                                    setPosterUrl(event.target.value)
                                  }
                                />
                                <button
                                  type="button"
                                  disabled={working || !posterUrl}
                                  onClick={() =>
                                    action('artwork/download-selected', {
                                      ...payload(selected),
                                      url: posterUrl,
                                    })
                                  }
                                >
                                  Download and lock poster
                                </button>
                                <button
                                  type="button"
                                  disabled={working || !selected.source_url}
                                  onClick={() =>
                                    action('artwork/refresh', payload(selected))
                                  }
                                >
                                  Refresh selected poster
                                </button>
                                <button
                                  type="button"
                                  onClick={() => setSelected(null)}
                                >
                                  Clear selection
                                </button>
                              </div>
                              {choices.length > 0 && (
                                <div className={styles.artworkInlineChoices}>
                                  {choices.map((choice, choiceIndex) => (
                                    <div
                                      key={choiceIndex}
                                      className={styles.row}
                                    >
                                      <span>
                                        {display(
                                          choice.title || choice.library_id
                                        )}{' '}
                                        ·{display(choice.entity)} #
                                        {display(choice.library_id)}
                                      </span>
                                      <button
                                        type="button"
                                        disabled={working}
                                        onClick={() =>
                                          action('artwork/choose', {
                                            ...payload(selected),
                                            source_manager: choice.manager,
                                            source_entity: choice.entity,
                                            source_library_id:
                                              choice.library_id,
                                            source_season: Number(
                                              choice.season ?? -1
                                            ),
                                          })
                                        }
                                      >
                                        Use this cached poster
                                      </button>
                                    </div>
                                  ))}
                                </div>
                              )}
                            </div>
                          </td>
                        </tr>
                      )}
                    </React.Fragment>
                  );
                })}
              </tbody>
            </table>
          </div>
          {!rows.length && <p>No matching artwork records.</p>}
          <div className={styles.actions}>
            <button
              type="button"
              disabled={page <= 1 || !ready}
              onClick={() => setPage((value) => value - 1)}
            >
              Previous
            </button>
            <span>
              Page {page} · {display(items.total)} total
            </span>
            <button
              type="button"
              disabled={!ready || items.hasMore !== true}
              onClick={() => setPage((value) => value + 1)}
            >
              Next
            </button>
          </div>
        </div>
      </details>
      <details className={`${styles.card} ${styles.artworkSection}`}>
        <summary>
          <strong>Export / import MVArtwork backup</strong>
        </summary>
        <p>
          Export a portable ZIP of your registered catalogue, cached posters and
          manual locks. IMDb databases and API keys are excluded.
        </p>
        <p className={styles.hint}>
          Large ZIP export/import requires the standalone MV API WebUI's
          verified streaming transfers. The Media Vision admin bridge does not
          forward binary archive uploads or downloads.
        </p>
        {standaloneUrl && (
          <a
            className={styles.externalLink}
            href={standaloneUrl}
            target="_blank"
            rel="noopener noreferrer"
          >
            Open standalone MV API WebUI for artwork backup
          </a>
        )}
      </details>
      <details className={`${styles.card} ${styles.artworkSection}`}>
        <summary>
          <strong>Upload a poster</strong>
        </summary>
        <p>
          Local JPEG, PNG and WebP poster uploads are managed in the standalone
          WebUI to preserve the original upload validation.
        </p>
        {standaloneUrl && (
          <a
            className={styles.externalLink}
            href={standaloneUrl}
            target="_blank"
            rel="noopener noreferrer"
          >
            Open standalone MV API WebUI to upload a poster
          </a>
        )}
      </details>
      {message && (
        <p role="status" className={styles.notice}>
          {message}
        </p>
      )}
    </>
  );
}
