/* eslint-disable react/jsx-no-bind, no-nested-ternary -- Dynamic artwork rows use item-specific controls. */
import React, { useCallback, useEffect, useRef, useState } from 'react';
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

export default function MvApiArtwork() {
  const [status, setStatus] = useState<JsonRecord>({});
  const [job, setJob] = useState<JsonRecord>({});
  const [library, setLibrary] = useState<JsonRecord>({});
  const [items, setItems] = useState<JsonRecord>({});
  const [activity, setActivity] = useState<JsonRecord>({});
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState('');
  const [manager, setManager] = useState('series');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(50);
  const [standaloneUrl, setStandaloneUrl] = useState('');
  const choosePanel = useRef<HTMLDetailsElement>(null);
  const [entity, setEntity] = useState('all');
  const [filter, setFilter] = useState('all');
  const [selected, setSelected] = useState<JsonRecord | null>(null);
  const [posterUrl, setPosterUrl] = useState('');
  const [choiceTerm, setChoiceTerm] = useState('');
  const [choices, setChoices] = useState<JsonRecord[]>([]);

  const refresh = useCallback(async () => {
    try {
      const state = await apiGet('artwork/status');
      const [task, sync] = await Promise.allSettled([
        apiGet('artwork/job'),
        apiGet('artwork/library/status'),
      ]);
      setStatus(state);
      setJob(task.status === 'fulfilled' ? task.value : {});
      setLibrary(sync.status === 'fulfilled' ? sync.value : {});
      setMessage('');
    } catch {
      setMessage('MVArtwork status is unavailable.');
    }
  }, []);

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
    } catch {
      setMessage('Could not retrieve artwork catalogue or activity.');
    }
  }, [manager, entity, filter, page, pageSize, search]);

  useEffect(() => {
    refresh().catch(() => undefined);
  }, [refresh]);
  useEffect(() => {
    getConnection()
      .then((connection) => setStandaloneUrl(connection.adminUrl))
      .catch(() => setStandaloneUrl(''));
  }, []);
  useEffect(() => {
    if (selected && choosePanel.current) choosePanel.current.open = true;
  }, [selected]);
  useEffect(() => {
    if (status.controlsEnabled) refreshLibrary().catch(() => undefined);
  }, [status.controlsEnabled, refreshLibrary]);

  async function action(path: string, payload: JsonRecord = {}) {
    if (busy) return;
    setBusy(true);

    try {
      await apiPost(path, payload);
      setMessage('MVArtwork operation accepted.');
      await refresh();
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
  const artworkStats = [
    ['Series + Season posters', posterCount('series', 'cached')],
    ['Movie posters', posterCount('movie', 'cached')],
    ['Series + Seasons missing', posterCount('series', 'missing')],
    ['Movies missing', posterCount('movie', 'missing')],
    ['Storage used', ready ? bytes(status.storageBytes) : '—'],
  ];

  const selectArtwork = (entry: JsonRecord) => {
    setSelected(entry);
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
            {status.installed
              ? ready
                ? 'Running'
                : 'Unavailable'
              : 'Not installed'}
          </span>
        </div>
        <p className={styles.hint}>
          Component installation, updates and events are managed under System →
          Updates. Poster downloads and title management are here.
        </p>
        <div className={styles.jobstate} role="status">
          {display(
            status.reason ||
              (ready ? 'MVArtwork is ready.' : 'Checking optional component…')
          )}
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
      <details className={styles.card}>
        <summary>
          <strong>Library synchronisation</strong>
        </summary>
        <p className={styles.hint}>
          Refresh registered Series, Seasons and Movies from Media Vision.
          Deleted entries are cleaned only after a complete verified sync.
        </p>
        <div className={styles.actions}>
          <button
            type="button"
            disabled={!ready || working}
            onClick={() => action('artwork/library/request')}
          >
            Sync Library
          </button>
          <label className={styles.inlineCheck}>
            <input
              type="checkbox"
              disabled={!ready || working}
              checked={sync.autoSync === true}
              onChange={(event) =>
                action('artwork/library/options', {
                  enabled: event.target.checked,
                })
              }
            />{' '}
            Auto Sync
          </label>
          <button
            className={styles.secondary}
            type="button"
            disabled={!ready || working}
            onClick={() => action('artwork/library/remove-stale')}
          >
            Remove Stale Artwork
          </button>
        </div>
        <div className={styles.jobstate}>
          Library sync: {display(sync.requestId)} · Series:{' '}
          {display(asObject(sync.snapshots).series)} · Movies:{' '}
          {display(asObject(sync.snapshots).movie)}
        </div>
        <p className={styles.hint}>
          Library sync activity is independently tracked for Series and Movies.
        </p>
      </details>
      <details className={styles.card}>
        <summary>
          <strong>Download and repair</strong>
        </summary>
        <p className={styles.hint}>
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
          <button
            className={styles.secondary}
            type="button"
            disabled={!ready || working || !selected?.source_url}
            onClick={() =>
              selected && action('artwork/refresh', payload(selected))
            }
          >
            Refresh selected poster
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
          <div className={styles.row}>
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
              {manager === 'series' && <option value="season">Seasons</option>}
            </select>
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
            <button
              type="button"
              disabled={!ready}
              onClick={() => refreshLibrary()}
            >
              Search
            </button>
          </div>
          <div className={styles.tableWrap}>
            <table className={styles.table}>
              <thead>
                <tr>
                  <th>Title / ID</th>
                  <th>Type</th>
                  <th>Status</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((item, i) => (
                  <tr key={i}>
                    <td>
                      {display(item.title || item.library_id || item.libraryId)}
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
                        type="button"
                        disabled={!ready}
                        onClick={() => selectArtwork(item)}
                      >
                        Select
                      </button>
                    </td>
                  </tr>
                ))}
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
      <details className={styles.card}>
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
      <details ref={choosePanel} className={styles.card}>
        <summary>Choose or download a poster</summary>
        {!selected ? (
          <p>Select a registered Series, Season or Movie above.</p>
        ) : (
          <>
            <p>
              Selected: {display(selected.title || selected.library_id)} ·
              {display(selected.entity)} · #{display(selected.library_id)}
            </p>
            <div className={styles.row}>
              <input
                aria-label="Find cached poster"
                value={choiceTerm}
                onChange={(event) => setChoiceTerm(event.target.value)}
              />
              <button type="button" disabled={working} onClick={findChoices}>
                Find cached posters
              </button>
            </div>
            <div className={styles.scroll}>
              {choices.map((choice, i) => (
                <div key={i} className={styles.row}>
                  <span>
                    {display(choice.title || choice.library_id)}·{' '}
                    {display(choice.entity)} #{display(choice.library_id)}
                  </span>
                  <button
                    type="button"
                    disabled={working}
                    onClick={() => {
                      if (!selected) return;
                      action('artwork/choose', {
                        ...payload(selected),
                        source_manager: choice.manager,
                        source_entity: choice.entity,
                        source_library_id: choice.library_id,
                        source_season: Number(choice.season ?? -1),
                      });
                    }}
                  >
                    Use this cached poster
                  </button>
                </div>
              ))}
            </div>
            <div className={styles.row}>
              <input
                type="url"
                aria-label="Approved poster URL"
                value={posterUrl}
                placeholder="Official HTTPS TVDB/TMDB image URL"
                onChange={(event) => setPosterUrl(event.target.value)}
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
            </div>
            <div className={styles.actions}>
              <button
                type="button"
                disabled={working || !selected.source_url}
                onClick={() => action('artwork/refresh', payload(selected))}
              >
                Refresh selected poster
              </button>
              <button type="button" onClick={() => setSelected(null)}>
                Clear selection
              </button>
            </div>
          </>
        )}
      </details>
      <details className={styles.card}>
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
