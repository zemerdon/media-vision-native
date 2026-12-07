import 'Components/NeonAction.css';
/* eslint-disable react/jsx-no-bind, no-nested-ternary -- Typed dataset rows and status controls use item-specific handlers. */
import React, { useCallback, useEffect, useRef, useState } from 'react';
import {
  apiGet,
  apiPost,
  asObject,
  asObjects,
  bytes,
  display,
  JsonRecord,
} from './apiClient';
import styles from './MvApiPage.css';

function DatasetRow({
  entry,
  disabled,
  onAction,
}: {
  entry: JsonRecord;
  disabled: boolean;
  onAction: (path: string, request?: JsonRecord) => void;
}) {
  const [url, setUrl] = useState(String(entry.url || ''));
  useEffect(() => setUrl(String(entry.url || '')), [entry.url]);
  const name = String(entry.name || '');
  return (
    <div className={styles.dataset}>
      <strong>{name}</strong>
      <p>
        Local {bytes(entry.localBytes)} · Remote {bytes(entry.remoteBytes)} ·
        Verified {display(entry.verifiedAtUtc)}
      </p>
      <div className={styles.row}>
        <input
          aria-label={`Dataset URL for ${name}`}
          type="url"
          value={url}
          onChange={(event) => setUrl(event.target.value)}
        />
      </div>
      <div className={styles.actions}>
        <button
          type="button"
          disabled={disabled}
          onClick={() => onAction(`database/datasets/${name}/url`, { url })}
        >
          Save URL
        </button>
        <button
          type="button"
          disabled={disabled}
          onClick={() => {
            if (window.confirm('Download or replace this IMDb dataset?')) {
              onAction(`database/download/${name}`);
            }
          }}
        >
          Download
        </button>
      </div>
      {Boolean(entry.error) && <p>{display(entry.error)}</p>}
    </div>
  );
}

export default function MvApiDatabase() {
  const [data, setData] = useState<JsonRecord>({});
  const [schedule, setSchedule] = useState<JsonRecord>({});
  const [busy, setBusy] = useState(false);
  const [isRefreshing, setIsRefreshing] = useState(false);
  const [hasLoaded, setHasLoaded] = useState(false);
  const [statusUnavailable, setStatusUnavailable] = useState(false);
  const refreshInFlight = useRef(false);
  const failedPolls = useRef(0);
  const [message, setMessage] = useState('');
  const [scheduleEnabled, setScheduleEnabled] = useState(false);
  const [scheduleZone, setScheduleZone] = useState('Australia/Brisbane');
  const [scheduleTimes, setScheduleTimes] = useState('03:00');
  const [scheduleDays, setScheduleDays] = useState<number[]>([
    0, 1, 2, 3, 4, 5, 6,
  ]);
  const [scheduleMode, setScheduleMode] = useState(
    'fresh-download-and-rebuild'
  );

  // A manual Refresh always requests fresh status and saved schedule.
  // Polling below refreshes status ONLY: never overwrite a schedule
  // currently being edited in the form.
  const refresh = useCallback(async () => {
    if (refreshInFlight.current) return false;
    refreshInFlight.current = true;
    setIsRefreshing(true);

    try {
      const [state, scheduleState] = await Promise.all([
        apiGet('database'),
        apiGet('database/schedule'),
      ]);
      setData(state);
      setSchedule(scheduleState);
      setHasLoaded(true);
      setStatusUnavailable(false);
      failedPolls.current = 0;
      setMessage('');
      const settings = asObject(scheduleState.settings);
      setScheduleEnabled(settings.enabled === true);
      setScheduleZone(String(settings.timeZone || 'Australia/Brisbane'));
      setScheduleTimes(
        Array.isArray(settings.times) ? settings.times.join(', ') : '03:00'
      );
      setScheduleDays(
        Array.isArray(settings.days)
          ? settings.days.map(Number)
          : [0, 1, 2, 3, 4, 5, 6]
      );
      setScheduleMode(String(settings.mode || 'fresh-download-and-rebuild'));
      return true;
    } catch {
      setHasLoaded(true);
      setStatusUnavailable(true);
      setMessage('Unable to load IMDb database status.');
      return false;
    } finally {
      refreshInFlight.current = false;
      setIsRefreshing(false);
    }
  }, []);

  useEffect(() => {
    let mounted = true;
    refresh().catch(() => undefined);

    const poll = () => {
      if (refreshInFlight.current) return;
      apiGet('database')
        .then((state) => {
          if (!mounted || refreshInFlight.current) return;
          setData(state);
          setHasLoaded(true);
          setStatusUnavailable(false);
          failedPolls.current = 0;
          setMessage((previous) =>
            previous === 'Unable to load IMDb database status.' ? '' : previous
          );
        })
        .catch(() => {
          if (!mounted || refreshInFlight.current) return;
          failedPolls.current += 1;

          if (failedPolls.current >= 2) {
            setHasLoaded(true);
            setStatusUnavailable(true);
          }
        });
    };

    const timer = window.setInterval(poll, 10000);

    const visible = () => {
      if (document.visibilityState === 'visible') poll();
    };

    document.addEventListener('visibilitychange', visible);

    return () => {
      mounted = false;
      window.clearInterval(timer);
      document.removeEventListener('visibilitychange', visible);
    };
  }, [refresh]);

  async function action(path: string, request: JsonRecord = {}) {
    if (busy) return;
    setBusy(true);
    setMessage('');

    try {
      await apiPost(path, request);
      const statusUpdated = await refresh();
      setMessage(
        statusUpdated
          ? 'MV API accepted the request.'
          : 'MV API accepted the request, but current status could not be refreshed.'
      );
    } catch {
      setMessage(
        'MV API rejected the request. Check current job and available space.'
      );
    } finally {
      setBusy(false);
    }
  }

  const db = asObject(data.database);
  const index = asObject(db.index);
  const job = asObject(data.job);
  const working = busy || job.active === true;
  const serving = db.servingEnabled === true;

  return (
    <>
      <section className={styles.card}>
        <h2>IMDb database management</h2>
        <p>
          Manual downloads, database builds, and optional scheduled refresh.
          Metadata lookups are unavailable during a rebuild.
        </p>
        <div className={styles.grid}>
          <div className={styles.stat}>
            <small>Service</small>
            <strong>
              {!hasLoaded
                ? 'Checking…'
                : statusUnavailable
                ? 'Unavailable'
                : db.ready
                ? 'Ready'
                : serving
                ? 'Not ready'
                : 'Stopped'}
            </strong>
          </div>
          <div className={styles.stat}>
            <small>SQLite size</small>
            <strong>{bytes(db.sizeBytes)}</strong>
          </div>
          <div className={styles.stat}>
            <small>Free space</small>
            <strong>{bytes(data.freeBytes)}</strong>
          </div>
          <div className={styles.stat}>
            <small>Titles</small>
            <strong>{display(index.titleCount)}</strong>
          </div>
          <div className={styles.stat}>
            <small>Episodes</small>
            <strong>{display(index.episodeCount)}</strong>
          </div>
          <div className={styles.stat}>
            <small>Available reserve</small>
            <strong>{bytes(data.reserveBytes)}</strong>
          </div>
        </div>
        {Boolean(db.reason) &&
          String(db.reason).trim() !==
            'Ready and serving metadata requests' && (
            <p role="status">{display(db.reason)}</p>
          )}
        <div className={styles.databaseWorkflow}>
          <div className={`${styles.actions} ${styles.databaseActions}`}>
            <button
              className="mv-neon-action"
              disabled={working || serving}
              type="button"
              title="Start serving IMDb metadata lookup requests."
              onClick={() => action('database/start')}
            >
              Start database
            </button>
            <button
              className="mv-neon-action"
              disabled={working || !serving}
              type="button"
              title="Pause IMDb metadata lookups without stopping the API WebUI or maintenance jobs."
              onClick={() => action('database/stop')}
            >
              Stop database
            </button>
            <button
              className="mv-neon-action"
              disabled={working}
              type="button"
              title="Check the latest available download sizes of configured IMDb datasets."
              onClick={() => action('database/check')}
            >
              Check remote sizes
            </button>
            <button
              className="mv-neon-action"
              disabled={working}
              type="button"
              title="Verify downloaded IMDb gzip files for integrity and completeness."
              onClick={() => action('database/verify')}
            >
              Verify all gzip files
            </button>
            <button
              className="mv-neon-action"
              disabled={working}
              type="button"
              title="Download all configured IMDb datasets from their source URLs."
              onClick={() => {
                if (
                  window.confirm('Download or replace all seven IMDb datasets?')
                ) {
                  action('database/download-all');
                }
              }}
            >
              Download all
            </button>
            <button
              className="mv-neon-action"
              disabled={working}
              type="button"
              title="Build or replace the SQLite database using verified datasets. Metadata lookups may be interrupted."
              onClick={() => {
                const required = db.filePresent ? 'REBUILD' : 'BUILD';
                const confirmed = window.prompt(
                  `This replaces the IMDb database and interrupts lookups. Type ${required}:`
                );
                if (confirmed === required)
                  action('database/build', { confirmation: required });
              }}
            >
              Build / Rebuild database
            </button>
            <button
              className="mv-neon-action"
              disabled={
                busy ||
                !job.active ||
                !String(job.kind || '').startsWith('download')
              }
              title="Cancel the active dataset download without removing completed files."
              type="button"
              onClick={() => action('database/cancel')}
            >
              Cancel download
            </button>
            <button
              className="mv-neon-action"
              disabled={busy || isRefreshing}
              type="button"
              title="Refresh current database status, storage information and job progress."
              aria-label={
                isRefreshing ? 'Refreshing IMDb status' : 'Refresh IMDb status'
              }
              onClick={refresh}
            >
              {isRefreshing ? (
                <span className={styles.refreshSpinner} aria-hidden="true" />
              ) : (
                'Refresh'
              )}
            </button>
          </div>
          <div className={styles.jobstate} role="status" aria-live="polite">
            Jobs: {display(job.kind)} · Stage: {display(job.stage)} ·{' '}
            {job.active ? 'Running' : 'Idle'}
          </div>
          {Number(job.totalBytes || 0) > 0 && (
            <progress
              max={Number(job.totalBytes)}
              value={Number(job.currentBytes || 0)}
            />
          )}
          {Boolean(job.log) && (
            <pre className={styles.log}>{display(job.log)}</pre>
          )}
          {Boolean(job.error) && (
            <p className={styles.error}>{display(job.error)}</p>
          )}
        </div>
        <details className={styles.datasetDetails}>
          <summary data-mv-heading="subsection">
            <strong>IMDb dataset sources</strong>
            <span>
              {asObjects(data.datasets).length} datasets · expand to configure
            </span>
          </summary>
          <p>
            Change each HTTPS source URL, inspect downloaded sizes and download
            files individually.
          </p>
          {asObjects(data.datasets).map((entry) => (
            <DatasetRow
              key={String(entry.name)}
              entry={entry}
              disabled={working}
              onAction={action}
            />
          ))}
          <p className={styles.hint}>
            Remote sizes depend on Content-Length. Downloads and rebuilds
            require adequate free space.
          </p>
        </details>
      </section>
      <details className={`${styles.card} ${styles.scheduleSection}`}>
        <summary data-mv-heading="subsection">
          <strong>Automatic IMDb updates and rebuilds</strong>
        </summary>
        <p className={styles.hint}>
          Disabled by default. Configure nightly or multiple times on selected
          days. Scheduling never installs software updates.
        </p>
        <p className={styles.hint}>
          <strong>Low-disk warning:</strong> On the 20 GiB profile, old IMDb
          downloads are removed before fetching new datasets. The current index
          remains available during download, but a rebuild replaces SQLite after
          capacity checks and has no automatic database rollback.
        </p>
        <div className={styles.row}>
          <label>
            <input
              className={styles.checkInput}
              type="checkbox"
              checked={scheduleEnabled}
              onChange={(e) => setScheduleEnabled(e.target.checked)}
            />{' '}
            Enabled
          </label>
        </div>
        <div className={styles.scheduleRow}>
          <label htmlFor="mvApiScheduleTimeZone">Time zone</label>
          <input
            id="mvApiScheduleTimeZone"
            value={scheduleZone}
            onChange={(e) => setScheduleZone(e.target.value)}
          />
        </div>
        <div className={styles.scheduleRow}>
          <label htmlFor="mvApiScheduleTimes">Times (HH:mm)</label>
          <input
            id="mvApiScheduleTimes"
            value={scheduleTimes}
            onChange={(e) => setScheduleTimes(e.target.value)}
          />
        </div>
        <div className={styles.scheduleRow}>
          <label htmlFor="mvApiScheduleMode">Mode</label>
          <select
            id="mvApiScheduleMode"
            value={scheduleMode}
            onChange={(e) => setScheduleMode(e.target.value)}
          >
            <option value="fresh-download-and-rebuild">
              Download and rebuild
            </option>
            <option value="local-rebuild">Rebuild local datasets</option>
          </select>
        </div>
        <div className={styles.row}>
          {[0, 1, 2, 3, 4, 5, 6].map((day) => (
            <label key={day}>
              <input
                className={styles.checkInput}
                type="checkbox"
                checked={scheduleDays.includes(day)}
                onChange={(e) =>
                  setScheduleDays((days) =>
                    e.target.checked
                      ? [...days, day].sort()
                      : days.filter((d) => d !== day)
                  )
                }
              />
              {['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'][day]}
            </label>
          ))}
        </div>
        <p>
          Next run: {display(schedule.nextRunAtUtc)} · Last outcome:{' '}
          {display(schedule.lastOutcome)}
        </p>
        <div className={styles.scheduleButtons}>
          <button
            className={styles.action}
            type="button"
            disabled={busy}
            onClick={() => {
              const confirmation = scheduleEnabled
                ? window.prompt(
                    'Type ENABLE AUTOMATIC REBUILD to permit scheduled database replacement:'
                  )
                : '';
              if (
                scheduleEnabled &&
                confirmation !== 'ENABLE AUTOMATIC REBUILD'
              )
                return;
              action('database/schedule', {
                settings: {
                  enabled: scheduleEnabled,
                  timeZone: scheduleZone,
                  times: scheduleTimes
                    .split(',')
                    .map((v) => v.trim())
                    .filter(Boolean),
                  days: scheduleDays,
                  mode: scheduleMode,
                },
                confirmation,
              });
            }}
          >
            Save schedule
          </button>
          <button
            type="button"
            className={styles.secondary}
            disabled={busy}
            onClick={refresh}
          >
            Reload saved schedule
          </button>
        </div>
        <p className={styles.hint}>
          Enabling requires typing ENABLE AUTOMATIC REBUILD. The API WebUI on
          port 9393 must remain restricted to a trusted network.
        </p>
      </details>
      {message && (
        <p role="status" className={styles.notice}>
          {message}
        </p>
      )}
    </>
  );
}
