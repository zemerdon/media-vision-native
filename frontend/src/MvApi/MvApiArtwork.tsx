/* eslint-disable react/jsx-no-bind, no-nested-ternary -- Dynamic artwork rows use item-specific controls. */
import React, { useCallback, useEffect, useState } from 'react';
import {
  apiGet,
  apiPost,
  asObject,
  asObjects,
  display,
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
        limit: '50',
        offset: String((page - 1) * 50),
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
  }, [manager, entity, filter, page, search]);

  useEffect(() => {
    refresh().catch(() => undefined);
  }, [refresh]);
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
        <h3>MVArtwork component</h3>
        <div className={styles.grid}>
          <div className={styles.stat}>
            <small>Installation</small>
            <strong>{status.installed ? 'Installed' : 'Not installed'}</strong>
          </div>
          <div className={styles.stat}>
            <small>Health</small>
            <strong>{ready ? 'Running' : 'Unavailable'}</strong>
          </div>
          <div className={styles.stat}>
            <small>Version</small>
            <strong>{display(status.version)}</strong>
          </div>
          <div className={styles.stat}>
            <small>Download queue</small>
            <strong>{status.paused ? 'Paused' : 'Enabled'}</strong>
          </div>
        </div>
        <p>{display(status.reason)}</p>
        <div className={styles.actions}>
          <button
            type="button"
            disabled={!ready || working}
            onClick={() => action('artwork/scan')}
          >
            Scan missing posters
          </button>
          <button
            type="button"
            disabled={!ready || working}
            onClick={() =>
              action(status.paused ? 'artwork/resume' : 'artwork/pause')
            }
          >
            {status.paused ? 'Resume downloads' : 'Pause downloads'}
          </button>
          <button
            type="button"
            disabled={!ready || working}
            onClick={() => action('artwork/library/request')}
          >
            Sync library
          </button>
          <button
            type="button"
            disabled={!ready || working}
            onClick={() => action('artwork/library/remove-stale')}
          >
            Remove stale artwork
          </button>
          <button type="button" disabled={busy} onClick={() => refresh()}>
            Refresh status
          </button>
        </div>
        <p>Series and Movies artwork records remain independently owned.</p>
        <label>
          <input
            type="checkbox"
            disabled={!ready || working}
            checked={sync.autoSync === true}
            onChange={(event) =>
              action('artwork/library/options', {
                enabled: event.target.checked,
              })
            }
          />
          Auto Sync library
        </label>
        <p>
          Sync status: {display(sync.requestId)} · Series:{' '}
          {display(asObject(sync.snapshots).series)}· Movies:{' '}
          {display(asObject(sync.snapshots).movie)}
        </p>
        {states.map((entry, i) => (
          <p key={i}>
            {display(entry.manager)}: {display(entry.total || entry.count)}{' '}
            records
          </p>
        ))}
        {Boolean(sync.requestId) && (
          <p>Library sync request: {display(sync.requestId)}</p>
        )}
        {Boolean(job.running) && <p>Maintenance: {display(job.stage)}</p>}
        {Boolean(job.error) && (
          <p className={styles.error}>{display(job.error)}</p>
        )}
      </section>
      <section className={styles.card}>
        <h3>Artwork catalogue</h3>
        <div className={styles.row}>
          <label htmlFor="mvArtworkManager">Manager</label>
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
          <select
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
          <select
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
          <input
            aria-label="Search artwork"
            placeholder="Title or ID"
            value={search}
            onChange={(event) => {
              setSearch(event.target.value);
              setPage(1);
            }}
          />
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
      </section>
      <details className={styles.card} open={selected !== null}>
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
        <summary>Artwork activity ({events.length})</summary>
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
      {ready && (
        <p>
          Database and MVArtwork software updates are managed independently on
          the System → Updates page.
        </p>
      )}
      {message && (
        <p role="status" className={styles.notice}>
          {message}
        </p>
      )}
      <p>
        Artwork cache export/import and individual poster operations remain
        available in the standalone MV API WebUI until the corresponding native
        controls are verified.
      </p>
    </>
  );
}
