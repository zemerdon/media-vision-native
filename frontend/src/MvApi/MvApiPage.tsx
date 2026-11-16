/* eslint-disable react/jsx-no-bind, no-nested-ternary -- Dynamic key rows and independent status tiles use scoped controls. */
import React, { useCallback, useEffect, useState } from 'react';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import {
  apiGet,
  apiPost,
  asObject,
  asObjects,
  bytes,
  display,
  getConnection,
  getStatus,
  JsonRecord,
  MvApiConnection,
  MvApiStatus,
  saveConnection,
} from './apiClient';
import MvApiArtwork from './MvApiArtwork';
import MvApiDatabase from './MvApiDatabase';
import styles from './MvApiPage.css';

export type MvApiView =
  | 'connection'
  | 'overview'
  | 'keys'
  | 'database'
  | 'activity'
  | 'artwork';

const titles: Record<MvApiView, string> = {
  connection: 'Connection',
  overview: 'Overview',
  keys: 'API Keys',
  database: 'IMDb Database',
  activity: 'Lookup Activity',
  artwork: 'Artwork',
};

function ConnectionEditor({
  connection,
  onSaved,
}: {
  connection: MvApiConnection;
  onSaved: () => void;
}) {
  const [url, setUrl] = useState(connection.adminUrl);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState('');

  useEffect(() => setUrl(connection.adminUrl), [connection.adminUrl]);

  const save = useCallback(async () => {
    setBusy(true);

    try {
      await saveConnection(url);
      window.dispatchEvent(new Event('mv-api-connection-changed'));
      onSaved();
      setMessage('MV API connection saved.');
    } catch {
      setMessage('Could not save the MV API address.');
    } finally {
      setBusy(false);
    }
  }, [url, onSaved]);

  return (
    <section className={styles.card}>
      <h3>Independent MV API WebUI connection</h3>
      <p>
        Enter the standalone MV API administrator URL, normally port 9393. Port
        9292 is for client metadata lookups, not administration.
      </p>
      <div className={styles.row}>
        <label htmlFor="mvApiAdminUrl">WebUI URL</label>
        <input
          id="mvApiAdminUrl"
          type="url"
          value={url}
          placeholder="http://mv-api-host:9393"
          onChange={(event) => setUrl(event.target.value)}
        />
        <button type="button" disabled={busy} onClick={save}>
          {busy ? 'Saving…' : 'Save connection'}
        </button>
      </div>
      <p>
        Administration remains passwordless. The Media Vision server maintains
        the existing WebUI session/CSRF connection; no extra API key or login is
        required.
      </p>
      {message && (
        <p className={styles.notice} role="status">
          {message}
        </p>
      )}
    </section>
  );
}

function Overview() {
  const [summary, setSummary] = useState<JsonRecord>({});
  const [error, setError] = useState('');
  const refresh = useCallback(async () => {
    try {
      const [database, keys, activity, artwork, releases] = await Promise.all([
        apiGet('database'),
        apiGet('keys'),
        apiGet('activity?limit=10'),
        apiGet('artwork/status'),
        apiGet('updates?channel=develop'),
      ]);
      setSummary({ database, keys, activity, artwork, releases });
      setError('');
    } catch {
      setError('Could not retrieve all MV API status information.');
    }
  }, []);

  useEffect(() => {
    refresh().catch(() => undefined);
  }, [refresh]);
  const db = asObject(asObject(summary.database).database);
  const index = asObject(db.index);
  const keyRows = asObjects(asObject(summary.keys).keys);
  const activity = asObject(summary.activity);
  const artwork = asObject(summary.artwork);
  const releases = asObject(summary.releases);

  return (
    <>
      <div className={styles.grid}>
        <div className={styles.stat}>
          <small>MV API version</small>
          <strong>{display(releases.installedVersion)}</strong>
        </div>
        <div className={styles.stat}>
          <small>IMDb database</small>
          <strong>
            {db.ready ? 'Serving' : db.servingEnabled ? 'Not ready' : 'Stopped'}
          </strong>
        </div>
        <div className={styles.stat}>
          <small>Indexed titles</small>
          <strong>{Number(index.titleCount || 0).toLocaleString()}</strong>
        </div>
        <div className={styles.stat}>
          <small>Active client keys</small>
          <strong>{keyRows.filter((key) => !key.revokedUtc).length}</strong>
        </div>
        <div className={styles.stat}>
          <small>Lookup requests</small>
          <strong>
            {Number(activity.totalRequests || 0).toLocaleString()}
          </strong>
        </div>
        <div className={styles.stat}>
          <small>MVArtwork</small>
          <strong>
            {artwork.installed
              ? artwork.healthy
                ? 'Running'
                : 'Unavailable'
              : 'Not installed'}
          </strong>
        </div>
      </div>
      <section className={styles.card}>
        <h3>Service summary</h3>
        <p>
          IMDb SQLite: {bytes(db.sizeBytes)} · Available disk:{' '}
          {bytes(asObject(summary.database).freeBytes)}
        </p>
        <p>
          MVArtwork version: {display(artwork.version)} · Failed lookups:{' '}
          {display(activity.failed)}
        </p>
        <p>
          Independent component updates are available under System → Updates.
        </p>
        <button
          className={styles.action}
          type="button"
          onClick={() => refresh()}
        >
          Refresh
        </button>
      </section>
      {error && <p className={`${styles.notice} ${styles.error}`}>{error}</p>}
    </>
  );
}

function Keys() {
  const [keys, setKeys] = useState<JsonRecord[]>([]);
  const [name, setName] = useState('');
  const [secret, setSecret] = useState('');
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState('');

  const load = useCallback(async () => {
    const registry = await apiGet('keys');
    setKeys(asObjects(registry.keys));
  }, []);
  useEffect(() => {
    load().catch(() => setMessage('Unable to load keys.'));
  }, [load]);

  async function mutate(path: string, request: JsonRecord) {
    setBusy(true);
    setMessage('');

    try {
      const result = await apiPost(path, request);
      if (typeof result.secret === 'string') setSecret(result.secret);
      await load();
      setMessage('API key registry updated.');
    } catch {
      setMessage(
        'Key operation failed. Check existing clients before retrying.'
      );
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <section className={styles.card}>
        <h3>Generate a client API key</h3>
        <div className={styles.row}>
          <input
            aria-label="Key description"
            maxLength={64}
            value={name}
            placeholder="Client description"
            onChange={(event) => setName(event.target.value)}
          />
          <button
            type="button"
            disabled={busy || !name.trim()}
            onClick={() => {
              mutate('keys', { name });
              setName('');
            }}
          >
            Generate
          </button>
        </div>
        {secret && (
          <div className={styles.notice}>
            <strong>New API key — shown only once</strong>
            <p>
              <code>{secret}</code>
            </p>
            <div className={styles.actions}>
              <button
                type="button"
                onClick={() => navigator.clipboard.writeText(secret)}
              >
                Copy
              </button>
              <button type="button" onClick={() => setSecret('')}>
                I saved this key
              </button>
            </div>
          </div>
        )}
      </section>
      <section className={styles.card}>
        <h3>Existing client keys</h3>
        <div className={styles.tableWrap}>
          <table className={styles.table}>
            <thead>
              <tr>
                <th>Client</th>
                <th>Prefix</th>
                <th>Status</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {keys.map((key) => {
                const id = String(key.id || '');
                const active = !key.revokedUtc;
                return (
                  <tr key={id}>
                    <td>{display(key.name)}</td>
                    <td>{display(key.prefix)}</td>
                    <td>{active ? 'Active' : 'Revoked'}</td>
                    <td>
                      <div className={styles.actions}>
                        {active && (
                          <>
                            <button
                              type="button"
                              disabled={busy}
                              onClick={() => {
                                const replacement = window.prompt(
                                  'Replacement key name:',
                                  `${String(key.name)} replacement`
                                );

                                if (
                                  replacement &&
                                  window.confirm(
                                    'Rotate now? The previous key immediately stops working.'
                                  )
                                ) {
                                  mutate(`keys/${id}/rotate`, {
                                    name: replacement,
                                    confirmation: 'ROTATE',
                                  });
                                }
                              }}
                            >
                              Rotate
                            </button>
                            <button
                              type="button"
                              disabled={busy}
                              onClick={() => {
                                if (
                                  window.confirm(
                                    'Revoke this API key immediately?'
                                  )
                                ) {
                                  mutate(`keys/${id}/revoke`, {
                                    confirmation: 'REVOKE',
                                  });
                                }
                              }}
                            >
                              Revoke
                            </button>
                          </>
                        )}
                        <button
                          type="button"
                          disabled={busy}
                          onClick={() => {
                            if (
                              window.confirm(
                                'Permanently delete this key record?'
                              )
                            ) {
                              mutate(`keys/${id}/delete`, {
                                confirmation: 'DELETE',
                              });
                            }
                          }}
                        >
                          Delete
                        </button>
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </section>
      {message && (
        <p role="status" className={styles.notice}>
          {message}
        </p>
      )}
    </>
  );
}

function Activity() {
  const [data, setData] = useState<JsonRecord>({});
  const [message, setMessage] = useState('');
  const refresh = useCallback(async () => {
    try {
      setData(await apiGet('activity?limit=250'));
      setMessage('');
    } catch {
      setMessage('Unable to load MV API lookup activity.');
    }
  }, []);
  useEffect(() => {
    refresh().catch(() => undefined);
  }, [refresh]);

  return (
    <>
      <div className={styles.grid}>
        {(['totalRequests', 'successful', 'failed'] as const).map((key) => (
          <div key={key} className={styles.stat}>
            <small>{key}</small>
            <strong>{Number(data[key] || 0).toLocaleString()}</strong>
          </div>
        ))}
      </div>
      <section className={styles.card}>
        <h3>Lookup clients</h3>
        <div className={styles.tableWrap}>
          <table className={styles.table}>
            <thead>
              <tr>
                <th>Client</th>
                <th>Requests</th>
                <th>Successful</th>
                <th>Failed</th>
              </tr>
            </thead>
            <tbody>
              {asObjects(data.byClient).map((item, i) => (
                <tr key={i}>
                  <td>{display(item.client)}</td>
                  <td>{display(item.requests)}</td>
                  <td>{display(item.successful)}</td>
                  <td>{display(item.failed)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>
      <section className={styles.card}>
        <h3>Recent lookups</h3>
        <div className={`${styles.tableWrap} ${styles.scroll}`}>
          <table className={styles.table}>
            <thead>
              <tr>
                <th>Time</th>
                <th>Client</th>
                <th>Lookup</th>
                <th>Target</th>
                <th>Status</th>
                <th>Duration</th>
              </tr>
            </thead>
            <tbody>
              {asObjects(data.recent).map((item, i) => (
                <tr key={i}>
                  <td>{display(item.timeUtc)}</td>
                  <td>{display(item.client)}</td>
                  <td>{display(item.lookup)}</td>
                  <td>{display(item.target)}</td>
                  <td>{display(item.status)}</td>
                  <td>{display(item.durationMs)} ms</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>
      <section className={styles.card}>
        <h3>Recent failures</h3>
        <div className={`${styles.tableWrap} ${styles.scroll}`}>
          <table className={styles.table}>
            <thead>
              <tr>
                <th>Time</th>
                <th>Client</th>
                <th>Target</th>
                <th>Status</th>
                <th>Reason</th>
              </tr>
            </thead>
            <tbody>
              {asObjects(data.failedRecent).map((item, i) => (
                <tr key={i}>
                  <td>{display(item.timeUtc)}</td>
                  <td>{display(item.client)}</td>
                  <td>{display(item.target)}</td>
                  <td>{display(item.status)}</td>
                  <td>{display(item.reason)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>
      <button className={styles.action} type="button" onClick={() => refresh()}>
        Refresh activity
      </button>
      {message && <p className={styles.notice}>{message}</p>}
    </>
  );
}

export default function MvApiPage({ view }: { view: MvApiView }) {
  const [connection, setConnection] = useState<MvApiConnection>({
    adminUrl: '',
    configured: false,
    passwordless: true,
  });
  const [status, setStatus] = useState<MvApiStatus>({
    configured: false,
    connected: false,
    message: 'Checking connection…',
  });

  const refresh = useCallback(() => {
    Promise.all([getConnection(), getStatus()])
      .then(([conn, state]) => {
        setConnection(conn);
        setStatus(state);
      })
      .catch(() =>
        setStatus({
          configured: false,
          connected: false,
          message: 'Unable to contact MV API.',
        })
      );
  }, []);

  useEffect(() => {
    refresh();
  }, [refresh]);

  return (
    <PageContent title={`MV API — ${titles[view]}`}>
      <PageContentBody>
        <div className={styles.panel}>
          <header className={styles.heading}>
            <h2>MV API · {titles[view]}</h2>
            <p>Independent metadata administration inside Media Vision.</p>
          </header>
          <p role="status" className={styles.notice}>
            {status.connected ? 'Connected' : 'Unavailable'} · {status.message}
          </p>
          {view === 'connection' && (
            <ConnectionEditor connection={connection} onSaved={refresh} />
          )}
          {view !== 'connection' && !status.connected && (
            <section className={styles.card}>
              <p>
                MV API is not reachable. Configure its WebUI address under
                Connection.
              </p>
              <p>No Series or Movies settings have been changed.</p>
            </section>
          )}
          {status.connected && view === 'overview' && <Overview />}
          {status.connected && view === 'keys' && <Keys />}
          {status.connected && view === 'database' && <MvApiDatabase />}
          {status.connected && view === 'activity' && <Activity />}
          {status.connected && view === 'artwork' && <MvApiArtwork />}
        </div>
      </PageContentBody>
    </PageContent>
  );
}
