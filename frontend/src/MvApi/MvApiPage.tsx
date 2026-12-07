/* eslint-disable react/jsx-no-bind, no-nested-ternary -- Dynamic key rows and independent status tiles use scoped controls. */
import React, { useCallback, useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import { copyTextWithFallback } from 'Utilities/Clipboard/copyTextWithFallback';
import formatTime from 'Utilities/Date/formatTime';
import formatAppVersion from 'Utilities/String/formatAppVersion';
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
  testConnection,
} from './apiClient';
import formatApiActivityTimestamp from './formatApiActivityTimestamp';
import MvApiArtwork from './MvApiArtwork';
import MvApiDatabase from './MvApiDatabase';
import styles from './MvApiPage.css';

export type MvApiView =
  | 'overview'
  | 'keys'
  | 'database'
  | 'activity'
  | 'artwork';

const titles: Record<MvApiView, string> = {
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
  const [testing, setTesting] = useState(false);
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

  const test = useCallback(async () => {
    if (busy) return;
    setBusy(true);
    setTesting(true);
    setMessage('');

    try {
      const result = await testConnection(url.trim());
      setMessage(result.message);
    } catch {
      setMessage(
        'Unable to test this MV API WebUI address. Check its URL and the Core server network.'
      );
    } finally {
      setBusy(false);
      setTesting(false);
    }
  }, [busy, url]);

  return (
    <section className={`${styles.card} ${styles.overviewConnection}`}>
      <h3 data-mv-heading="section">Independent MV API WebUI connection</h3>
      <p className={styles.connectionGuidance}>
        Enter the standalone MV API administrator URL, normally port 9393. Port
        9292 is for client metadata lookups, not administration.
      </p>
      <div className={styles.connectionRow}>
        <label htmlFor="mvApiAdminUrl">WebUI URL</label>
        <input
          id="mvApiAdminUrl"
          type="url"
          value={url}
          placeholder="http://mv-api-host:9393"
          onChange={(event) => setUrl(event.target.value)}
        />
        <div className={styles.connectionActions}>
          <button type="button" disabled={busy || !url.trim()} onClick={test}>
            {testing ? 'Testing…' : 'Test Connection'}
          </button>
          <button type="button" disabled={busy} onClick={save}>
            {busy && !testing ? 'Saving…' : 'Save Connection'}
          </button>
        </div>
      </div>
      <p className={styles.connectionGuidance}>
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
      const [database, keys, releases] = await Promise.all([
        apiGet('database'),
        apiGet('keys'),
        apiGet('updates?channel=stable'),
      ]);
      setSummary({ database, keys, releases });
      setError('');
    } catch {
      setError('Could not retrieve MV API service information.');
    }
  }, []);

  useEffect(() => {
    refresh().catch(() => undefined);
  }, [refresh]);

  const db = asObject(asObject(summary.database).database);
  const index = asObject(db.index);
  const keys = asObjects(asObject(summary.keys).keys);
  const releases = asObject(summary.releases);

  return (
    <>
      <div className={`${styles.grid} ${styles.overviewStats}`}>
        <article className={styles.stat}>
          <small>Client API</small>
          <strong>Port 9292</strong>
          <span>Metadata lookup service</span>
        </article>
        <article className={styles.stat}>
          <small>IMDb index</small>
          <strong>
            {db.ready ? 'Ready' : db.servingEnabled ? 'Not ready' : 'Stopped'}
          </strong>
          <span>
            {Number(index.titleCount || 0).toLocaleString()} indexed titles
          </span>
        </article>
        <article className={styles.stat}>
          <small>Active client keys</small>
          <strong>{keys.filter((key) => !key.revokedUtc).length}</strong>
          <span>Managed credentials</span>
        </article>
        <article className={styles.stat}>
          <small>Installed version</small>
          <strong>
            {formatAppVersion(display(releases.installedVersion))}
          </strong>
          <span>Independent release channel</span>
        </article>
      </div>
      <section className={`${styles.card} ${styles.overviewCard}`}>
        <h2>Metadata API at a glance</h2>
        <p className={styles.overviewDescription}>
          Manage Media Vision’s independent IMDb metadata service without
          changing its client API or source datasets.
        </p>
        <div className={styles.overviewLine}>
          <span>API access</span>
          <code>Port 9292</code>
        </div>
        <div className={styles.overviewLine}>
          <span>Admin interface</span>
          <code>Port 9393</code>
        </div>
        <div className={styles.overviewLine}>
          <span>IMDb refresh</span>
          <span>Manual only unless scheduled</span>
        </div>
        <div className={styles.overviewLine}>
          <span>Software releases</span>
          <span>Independent MV API channel</span>
        </div>
        <div className={styles.overviewActions}>
          <div className={styles.shortcuts}>
            <Link to="/mvapi/keys">Manage API keys</Link>
            <Link to="/mvapi/database">Database status</Link>
            <Link to="/system/updates">Software updates</Link>
          </div>
          <button
            type="button"
            title="Refresh the MV API service, IMDb database and release status."
            onClick={refresh}
          >
            Refresh status
          </button>
        </div>
        <p className={styles.overviewDescription}>
          Local IMDb SQLite: {bytes(db.sizeBytes)} · Available disk:{' '}
          {bytes(asObject(summary.database).freeBytes)}
        </p>
      </section>
      {error && (
        <p className={styles.error} role="status">
          {error}
        </p>
      )}
    </>
  );
}

function Keys() {
  const [keys, setKeys] = useState<JsonRecord[]>([]);
  const [name, setName] = useState('');
  const [secret, setSecret] = useState('');
  const [copyFeedback, setCopyFeedback] = useState('');
  const secretRef = useRef<HTMLElement>(null);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState('');

  const load = useCallback(async () => {
    const registry = await apiGet('keys');
    setKeys(asObjects(registry.keys));
  }, []);
  useEffect(() => {
    load().catch(() => setMessage('Unable to load keys.'));
  }, [load]);

  async function mutate(path: string, request: JsonRecord): Promise<boolean> {
    if (busy) return false;
    setBusy(true);
    setMessage('');

    try {
      const result = await apiPost(path, request);

      if (typeof result.secret === 'string') {
        setSecret(result.secret);
        setCopyFeedback('');
      }

      // The remote mutation may have succeeded even if the follow-up
      // registry refresh fails. Never encourage an unsafe duplicate retry.
      try {
        await load();
        setMessage('API key registry updated.');
      } catch {
        setMessage(
          'API key action accepted, but the registry could not be refreshed. Check current keys before retrying.'
        );
      }

      return true;
    } catch {
      setMessage(
        'Key operation failed. Check existing clients before retrying.'
      );
      return false;
    } finally {
      setBusy(false);
    }
  }

  const handleCopySecret = useCallback(async () => {
    const result = await copyTextWithFallback(secret, secretRef.current);
    setCopyFeedback(
      result === 'copied'
        ? 'Key copied. Store it securely.'
        : result === 'selected'
        ? 'Clipboard is restricted. Key selected: press Ctrl+C or Cmd+C.'
        : 'Clipboard is unavailable. Select the visible key to copy manually.'
    );
  }, [secret]);

  return (
    <>
      <section className={styles.card}>
        <div className={styles.splitTitle}>
          <div>
            <h2>API keys</h2>
            <p>
              No administrator login. Anyone who can access the standalone WebUI
              can create or revoke keys.
            </p>
          </div>
          <span className={styles.productBadge}>
            Passwordless administration
          </span>
        </div>
      </section>
      {secret && (
        <div className={styles.notice}>
          <strong>New API key — shown only once</strong>
          <p>
            <code ref={secretRef}>{secret}</code>
          </p>
          <div className={styles.actions}>
            <button type="button" onClick={handleCopySecret}>
              Copy
            </button>
            <button
              type="button"
              onClick={() => {
                setSecret('');
                setCopyFeedback('');
              }}
            >
              I saved this key
            </button>
          </div>
          {copyFeedback && <p role="status">{copyFeedback}</p>}
        </div>
      )}
      <section className={styles.card}>
        <h3 data-mv-heading="section">Create a client key</h3>
        <div className={styles.keyField}>
          <label htmlFor="mvApiKeyName">Description / client name</label>
          <div className={`${styles.row} ${styles.keyRow}`}>
            <input
              id="mvApiKeyName"
              aria-label="Key description"
              maxLength={64}
              value={name}
              placeholder="e.g. Media Vision Series"
              onChange={(event) => setName(event.target.value)}
            />
            <button
              type="button"
              disabled={busy || !name.trim()}
              onClick={async () => {
                if (await mutate('keys', { name: name.trim() })) setName('');
              }}
            >
              Generate key
            </button>
          </div>
          <p className={styles.keyHelp}>
            Create a replacement key first, configure the client, test
            connectivity, then revoke the old key.
          </p>
        </div>
      </section>
      <section className={styles.card}>
        <h3 data-mv-heading="section">Existing keys</h3>
        <div className={styles.tableWrap} tabIndex={0}>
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
  const uiSettings = useUiSettingsValues();
  const lookupLimit = [50, 100, 250, 500].includes(
    uiSettings?.mvApiActivityRows ?? 250
  )
    ? uiSettings?.mvApiActivityRows ?? 250
    : 250;
  const lookupHeight = Math.min(
    1200,
    Math.max(160, uiSettings?.mvApiActivityHeight ?? 340)
  );
  const dateFormat = uiSettings?.shortDateFormat || 'DD/MM/YYYY';
  const timeFormat = uiSettings?.timeFormat || 'h(:mm)a';
  const [data, setData] = useState<JsonRecord>({});
  const [message, setMessage] = useState('');
  const [lastRefresh, setLastRefresh] = useState('');
  const refresh = useCallback(async () => {
    try {
      setData(await apiGet(`activity?limit=${lookupLimit}`));
      setLastRefresh(
        formatTime(new Date(), timeFormat, { includeMinuteZero: true })
      );
      setMessage('');
    } catch {
      setMessage('Unable to load MV API lookup activity.');
    }
  }, [lookupLimit, timeFormat]);
  useEffect(() => {
    refresh().catch(() => undefined);
  }, [refresh]);

  const clients = asObjects(data.byClient);
  const recent = asObjects(data.recent);
  const failures = asObjects(data.failedRecent);

  return (
    <section className={styles.card}>
      <div className={styles.splitTitle}>
        <div>
          <h2>Lookup activity</h2>
          <p>
            Request counts, client identity and recent IMDb searches. Showing
            the latest {lookupLimit} requests and failed lookups, using the
            global Activity Display preference. Counts reset when the API
            restarts.
          </p>
        </div>
        <button className={styles.secondary} type="button" onClick={refresh}>
          Refresh
        </button>
      </div>
      <div className={styles.grid}>
        {[
          ['Total requests', Number(data.totalRequests || 0).toLocaleString()],
          ['Successful', Number(data.successful || 0).toLocaleString()],
          ['Failed', Number(data.failed || 0).toLocaleString()],
          ['Last refresh', lastRefresh || '—'],
        ].map(([label, value]) => (
          <article key={label} className={styles.stat}>
            <small>{label}</small>
            <strong>{value}</strong>
          </article>
        ))}
      </div>
      <h3 data-mv-heading="section">Requests by client key</h3>
      <div className={styles.tableWrap} tabIndex={0}>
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
            {clients.map((item, i) => (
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
      <details className={styles.nestedCard}>
        <summary data-mv-heading="subsection">
          <strong>Failed lookups</strong>{' '}
          <span>{failures.length} recorded</span>
        </summary>
        <p className={styles.hint}>
          Recent failed requests, newest first. Keys and raw responses are never
          stored.
        </p>
        <div className={styles.tableWrap} tabIndex={0}>
          <table className={styles.table}>
            <thead>
              <tr>
                <th>Time</th>
                <th>Client</th>
                <th>Source IP</th>
                <th>Lookup</th>
                <th>Title / ID</th>
                <th>HTTP</th>
                <th>Reason</th>
              </tr>
            </thead>
            <tbody>
              {failures.map((item, i) => (
                <tr key={i}>
                  <td>
                    {formatApiActivityTimestamp(
                      item.timeUtc,
                      dateFormat,
                      timeFormat
                    )}
                  </td>
                  <td>{display(item.client)}</td>
                  <td>{display(item.sourceIp)}</td>
                  <td>{display(item.lookup)}</td>
                  <td>{display(item.target)}</td>
                  <td>{display(item.status)}</td>
                  <td>{display(item.reason)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
      <h3 data-mv-heading="section">Recent lookups</h3>
      <div
        className={styles.tableWrap}
        tabIndex={0}
        aria-label="Scroll recent API lookups"
        style={{ maxHeight: lookupHeight, overflowY: 'auto' }}
      >
        <table className={styles.table}>
          <thead>
            <tr>
              <th>Time</th>
              <th>Client</th>
              <th>Source IP</th>
              <th>Lookup</th>
              <th>Title / ID</th>
              <th>HTTP</th>
              <th>Duration</th>
            </tr>
          </thead>
          <tbody>
            {recent.map((item, i) => (
              <tr key={i}>
                <td>
                  {formatApiActivityTimestamp(
                    item.timeUtc,
                    dateFormat,
                    timeFormat
                  )}
                </td>
                <td>{display(item.client)}</td>
                <td>{display(item.sourceIp)}</td>
                <td>{display(item.lookup)}</td>
                <td>{display(item.target)}</td>
                <td>{display(item.status)}</td>
                <td>{display(item.durationMs)} ms</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p className={styles.hint}>
        Activity is stored in volatile memory only. API keys and request headers
        are never displayed.
      </p>
      {message && (
        <p className={styles.notice} role="status">
          {message}
        </p>
      )}
    </section>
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

  // Keep the badge neutral until a real status response or a confirmed
  // sequence of failures. One transient timeout must not turn it red.
  const [hasCheckedStatus, setHasCheckedStatus] = useState(false);
  const failures = useRef(0);
  const refresh = useCallback(() => {
    getConnection()
      .then((conn) => setConnection(conn))
      .catch(() => undefined);
    getStatus()
      .then((state) => {
        if (!state.configured || state.connected) {
          failures.current = 0;
          setStatus(state);
          setHasCheckedStatus(true);
        } else {
          failures.current += 1;

          if (failures.current >= 3) {
            setStatus(state);
            setHasCheckedStatus(true);
          }
        }
      })
      .catch(() => {
        failures.current += 1;

        if (failures.current >= 3) {
          setStatus((previous) => ({
            ...previous,
            connected: false,
            message: 'Unable to contact MV API.',
          }));
          setHasCheckedStatus(true);
        }
      });
  }, []);

  useEffect(() => {
    refresh();
    const timer = window.setInterval(refresh, 10000);

    const visible = () => {
      if (document.visibilityState === 'visible') refresh();
    };

    document.addEventListener('visibilitychange', visible);
    window.addEventListener('mv-api-connection-changed', refresh);

    return () => {
      window.clearInterval(timer);
      document.removeEventListener('visibilitychange', visible);
      window.removeEventListener('mv-api-connection-changed', refresh);
    };
  }, [refresh]);

  const connectionState = !hasCheckedStatus
    ? 'checking'
    : status.connected
    ? 'connected'
    : 'disconnected';

  return (
    <PageContent title={`MV API — ${titles[view]}`}>
      <PageContentBody>
        <div className={styles.panel}>
          <div className={styles.breadcrumb}>
            MEDIA VISION <span>/</span> METADATA API <span>/</span>
            <strong>{titles[view]}</strong>
          </div>
          <header className={styles.heading}>
            <div>
              <h2 data-mv-heading="page">{titles[view]}</h2>
              <p>
                {view === 'overview'
                  ? 'Service status, keys, database and software updates.'
                  : view === 'keys'
                  ? 'Create and manage your metadata client credentials.'
                  : view === 'database'
                  ? 'IMDb database downloads, verification and maintenance.'
                  : view === 'activity'
                  ? 'Request counts, client identity and recent IMDb searches.'
                  : view === 'artwork'
                  ? 'Independent poster management for registered libraries.'
                  : 'Independent poster management for registered libraries.'}
              </p>
            </div>
            <Link
              to="/mvapi/overview"
              className={`${styles.productBadge} ${
                connectionState === 'connected'
                  ? styles.productBadgeConnected
                  : connectionState === 'disconnected'
                  ? styles.productBadgeDisconnected
                  : styles.productBadgeChecking
              }`}
              title="Open MV API Overview and connection settings"
              aria-label={`MV API ${connectionState}. Open Overview connection settings.`}
            >
              <span aria-live="polite">
                MV API ·{' '}
                {connectionState === 'connected'
                  ? 'Connected'
                  : connectionState === 'disconnected'
                  ? 'Disconnected'
                  : 'Checking…'}
              </span>
            </Link>
          </header>
          {!status.connected && (
            <p role="status" className={styles.notice}>
              {status.message}
            </p>
          )}
          {view === 'overview' && (
            <>
              {status.connected && <Overview />}
              <ConnectionEditor connection={connection} onSaved={refresh} />
            </>
          )}
          {view !== 'overview' && !status.connected && (
            <section className={styles.card}>
              <p>
                MV API is not reachable. Configure its WebUI address under MV
                API → Overview.
              </p>
              <p>No Series or Movies settings have been changed.</p>
            </section>
          )}
          {status.connected && view === 'keys' && <Keys />}
          {status.connected && view === 'database' && <MvApiDatabase />}
          {status.connected && view === 'activity' && <Activity />}
          {status.connected && view === 'artwork' && <MvApiArtwork />}
        </div>
      </PageContentBody>
    </PageContent>
  );
}
