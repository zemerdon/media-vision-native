/* eslint-disable react/jsx-no-bind -- Independent component controls have explicit handlers. */
import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import { apiGet, asObject, getStatus } from 'MvApi/apiClient';
import { useRestart } from 'System/useSystem';
import formatBytes from 'Utilities/Number/formatBytes';
import styles from './ComponentRecovery.css';

interface Selection {
  core: boolean;
  mediaCover: boolean;
  customState: boolean;
  apiConfig: boolean;
  imdb: boolean;
  artwork: boolean;
}
interface Component {
  id: string;
  bytes: number;
  available?: boolean;
}
interface Inventory {
  components?: Component[];
  freeBytes?: number;
}
interface RecoveryEntry {
  id: string;
  name: string;
  bytes: number;
  sha256: string;
}
interface Manifest {
  schemaVersion: number;
  product: string;
  coreVersion: string;
  selection: Selection;
  entries: RecoveryEntry[];
}
interface Job {
  id: string;
  kind: 'backup' | 'restore';
  state: string;
  stage: string;
  processedBytes: number;
  totalBytes: number;
  percent: number | null;
  activity: string[];
  manifest?: Manifest;
  canDownload: boolean;
  restartCoreRequired?: boolean;
  restartApiRequired?: boolean;
  error?: string;
}
interface OperationProgress {
  operation: string;
  state: string;
  phase: string;
  percent: number | null;
  activity: string[];
}

const defaults: Selection = {
  core: true,
  mediaCover: true,
  customState: true,
  apiConfig: false,
  imdb: false,
  artwork: false,
};
const names: Record<keyof Selection, string> = {
  core: 'Core database and configuration',
  mediaCover: 'MediaCover — cached posters and local artwork',
  customState: 'Persistent custom application data',
  apiConfig: 'MV API configuration, keys and schedule',
  imdb: 'MV API IMDb SQLite database (large, optional)',
  artwork: 'MVArtwork catalogue, posters and manual locks',
};
const options: (keyof Selection)[] = [
  'core',
  'mediaCover',
  'customState',
  'apiConfig',
  'imdb',
  'artwork',
];
const endpoint = `${window.MediaVision.urlBase}/api/v5/system/backup`;
const authorization = {
  'X-Api-Key': window.MediaVision.apiKey,
  'X-MediaVision-Client': 'MediaVision',
};

async function call<T>(path: string, body?: object): Promise<T> {
  const response = await fetch(endpoint + path, {
    method: body ? 'POST' : 'GET',
    headers: { ...authorization, 'Content-Type': 'application/json' },
    body: body ? JSON.stringify(body) : undefined,
  });

  if (!response.ok) {
    throw new Error(
      `Component recovery request failed (HTTP ${response.status})`
    );
  }

  return response.json() as Promise<T>;
}

function size(value: number | null | undefined) {
  return typeof value === 'number' && Number.isFinite(value) && value >= 0
    ? formatBytes(value)
    : 'Size unavailable';
}

export default function ComponentRecovery() {
  const { mutate: restart } = useRestart();
  const [selection, setSelection] = useState<Selection>(defaults);
  const [restoreSelection, setRestoreSelection] = useState<Selection>(defaults);
  const [local, setLocal] = useState<Inventory | null>(null);
  const [remote, setRemote] = useState<Inventory | null>(null);
  const [artworkBytes, setArtworkBytes] = useState<number | null>(null);
  const [artworkAvailable, setArtworkAvailable] = useState(false);
  const [connected, setConnected] = useState(false);
  const [loadingLocal, setLoadingLocal] = useState(true);
  const [loadingRemote, setLoadingRemote] = useState(true);
  const [job, setJob] = useState<Job | null>(null);
  const [coreProgress, setCoreProgress] = useState<OperationProgress | null>(
    null
  );
  const [uploadPercent, setUploadPercent] = useState<number | null>(null);
  const [uploading, setUploading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const fileRef = useRef<HTMLInputElement>(null);

  const refresh = useCallback(async () => {
    setLoadingLocal(true);
    setLoadingRemote(true);
    setError('');

    try {
      setLocal(await call<Inventory>('/components'));
    } catch {
      setLocal(null);
      setError('Could not measure Core component sizes.');
    } finally {
      setLoadingLocal(false);
    }

    try {
      const status = await getStatus();

      if (!status.connected) {
        setConnected(false);
        setRemote(null);
        setArtworkAvailable(false);
        setArtworkBytes(null);
        setSelection((value) => ({
          ...value,
          apiConfig: false,
          imdb: false,
          artwork: false,
        }));
        return;
      }

      setConnected(true);
      const [componentResult, artworkResult] = await Promise.allSettled([
        apiGet('backup/components'),
        apiGet('artwork/status'),
      ]);
      const inventory =
        componentResult.status === 'fulfilled'
          ? (componentResult.value as unknown as Inventory)
          : null;
      const artwork =
        artworkResult.status === 'fulfilled'
          ? asObject(artworkResult.value)
          : {};
      const available = artwork.installed === true && artwork.healthy === true;
      setRemote(inventory);
      setArtworkAvailable(available);
      setArtworkBytes(
        typeof artwork.storageBytes === 'number' ? artwork.storageBytes : null
      );
      setSelection((value) => ({
        ...value,
        apiConfig: inventory !== null,
        artwork: available,
      }));
    } catch {
      setConnected(false);
      setRemote(null);
      setArtworkAvailable(false);
      setArtworkBytes(null);
    } finally {
      setLoadingRemote(false);
    }
  }, []);

  useEffect(() => {
    refresh().catch(() => undefined);
  }, [refresh]);

  useEffect(() => {
    if (
      !job?.id ||
      !['running', 'uploading', 'preparing'].includes(job.state)
    ) {
      return undefined;
    }

    let active = true;

    const poll = async () => {
      try {
        const current = await call<Job>(`/bundle/${job.id}`);
        if (active) setJob(current);

        if (current.stage.includes('Core')) {
          const progress = await call<OperationProgress>('/progress');
          if (active) setCoreProgress(progress);
        }
      } catch {
        if (active) setNotice('Unable to refresh activity; retrying.');
      }
    };

    poll().catch(() => undefined);
    const timer = window.setInterval(() => poll().catch(() => undefined), 1000);

    return () => {
      active = false;
      window.clearInterval(timer);
    };
  }, [job?.id, job?.state]);

  const measurements = useMemo(() => {
    const result: Partial<Record<keyof Selection, number>> = {};

    for (const item of local?.components ?? []) {
      if (item.id === 'core' || item.id === 'mediaCover') {
        result[item.id] = item.bytes;
      }

      if (item.id === 'custom') result.customState = item.bytes;
    }

    for (const item of remote?.components ?? []) {
      if (item.id === 'apiConfig' || item.id === 'imdb') {
        result[item.id] = item.bytes;
      }
    }

    if (artworkBytes !== null) result.artwork = artworkBytes;
    return result;
  }, [local, remote, artworkBytes]);

  const total = options.reduce(
    (sum, key) => sum + (selection[key] ? measurements[key] ?? 0 : 0),
    0
  );
  const incomplete = options.some(
    (key) => selection[key] && measurements[key] === undefined
  );
  const hasSelection =
    selection.core ||
    selection.apiConfig ||
    selection.imdb ||
    selection.artwork;
  const localFreeBytes = local?.freeBytes ?? 0;
  // Bundle creation stages independent archives and the portable ZIP
  // alongside each other; leave a conservative two-times space reserve.
  const insufficientSpace =
    !!local && !incomplete && total > 0 && localFreeBytes < total * 2;
  const active = job?.state === 'running' || uploading;
  const blocked = busy || saving || active;

  const selectComponent = useCallback(
    (key: keyof Selection, value: boolean) => {
      setSelection((previous) => ({
        ...previous,
        [key]: value,
        ...(key === 'core' && !value
          ? { mediaCover: false, customState: false }
          : {}),
      }));
    },
    []
  );

  const beginBackup = useCallback(async () => {
    setBusy(true);
    setError('');
    setNotice('');
    setCoreProgress(null);

    try {
      setJob(await call<Job>('/bundle/create', selection));
    } catch {
      setError(
        'Backup cannot start. Check the component connection and free space.'
      );
    } finally {
      setBusy(false);
    }
  }, [selection]);

  const upload = useCallback(async (file: File) => {
    setError('');
    setUploading(true);
    setUploadPercent(0);
    setCoreProgress(null);

    try {
      const prepared = await call<Job>('/bundle/prepare', {});
      const result = await new Promise<Job>((resolve, reject) => {
        const xhr = new XMLHttpRequest();
        xhr.open('POST', `${endpoint}/bundle/${prepared.id}/upload`);
        xhr.setRequestHeader('X-Api-Key', authorization['X-Api-Key']);
        xhr.setRequestHeader('X-MediaVision-Client', 'MediaVision');
        xhr.setRequestHeader('Content-Type', 'application/zip');

        xhr.upload.onprogress = (event) => {
          if (event.lengthComputable) {
            setUploadPercent(Math.round((100 * event.loaded) / event.total));
          }
        };

        xhr.onerror = () => reject(new Error('Network error'));

        xhr.onload = () => {
          if (xhr.status >= 200 && xhr.status < 300) {
            try {
              resolve(JSON.parse(xhr.responseText) as Job);
            } catch {
              reject(new Error('Invalid response'));
            }
          } else {
            reject(new Error('Archive rejected'));
          }
        };

        xhr.send(file);
      });
      setJob(result);
      if (result.manifest) setRestoreSelection(result.manifest.selection);
    } catch {
      setError(
        'Recovery upload failed validation. No components were restored.'
      );
    } finally {
      setUploading(false);
      setUploadPercent(null);
    }
  }, []);

  const startRestore = useCallback(async () => {
    if (!job?.id || job.state !== 'ready') return;
    const chosen = options
      .filter((key) => restoreSelection[key])
      .map((key) => names[key]);
    if (!chosen.length) return;
    if (
      !window.confirm(
        `Restore these verified components? Selected databases and settings may ` +
          `be replaced. MVArtwork uses safe merge. Review media mounts first.\n\n${chosen.join(
            '\n'
          )}`
      )
    )
      return;

    setBusy(true);
    setError('');

    try {
      setJob(await call<Job>(`/bundle/${job.id}/restore`, restoreSelection));
    } catch {
      setError(
        'Could not start restore. Verify the remote connection and choices.'
      );
    } finally {
      setBusy(false);
    }
  }, [job?.id, job?.state, restoreSelection]);

  const save = useCallback(async () => {
    if (!job?.id || !job.canDownload) return;
    setSaving(true);
    setError('');

    try {
      const picker = (
        window as Window & {
          showSaveFilePicker?: (options: {
            suggestedName: string;
          }) => Promise<{ createWritable(): Promise<WritableStream> }>;
        }
      ).showSaveFilePicker;
      const handle = picker
        ? await picker({
            suggestedName: 'media-vision-recovery.zip',
          })
        : null;
      const totalBytes =
        job.manifest?.entries.reduce((sum, entry) => sum + entry.bytes, 0) ?? 0;

      if (!handle && totalBytes > 1024 * 1024 * 1024) {
        throw new Error('Streaming Save is required for a large bundle.');
      }

      const response = await fetch(`${endpoint}/bundle/${job.id}/download`, {
        headers: authorization,
      });
      if (!response.ok || !response.body)
        throw new Error('Bundle unavailable.');

      if (handle) {
        await response.body.pipeTo(await handle.createWritable());
      } else {
        const link = document.createElement('a');
        const url = URL.createObjectURL(await response.blob());
        link.href = url;
        link.download = 'media-vision-recovery.zip';
        link.click();
        window.setTimeout(() => URL.revokeObjectURL(url), 1000);
      }

      setNotice('Recovery ZIP saved; keep a copy outside the LXC.');
    } catch {
      setError('Could not save recovery ZIP. Retry before bundle expiry.');
    } finally {
      setSaving(false);
    }
  }, [job]);

  const coreActive =
    job?.stage.includes('Core') && coreProgress?.state === 'running';
  let percent = job?.percent;
  let phase = job?.stage;

  if (coreActive) {
    percent = coreProgress?.percent;
    phase = coreProgress?.phase;
  }

  if (uploading) {
    percent = uploadPercent;
    phase = 'Uploading recovery bundle';
  }

  return (
    <section
      className={styles.panel}
      aria-label="Backup components and recovery"
    >
      <div className={styles.heading}>
        <h2>Backup Components</h2>
        <button
          type="button"
          disabled={blocked || loadingLocal || loadingRemote}
          onClick={() => refresh().catch(() => undefined)}
        >
          Refresh component sizes
        </button>
      </div>
      <p className={styles.description}>
        Select independent components for a portable recovery ZIP. Sizes are
        measured live; compression changes final size.
      </p>

      <div className={styles.componentList}>
        {options.map((key) => {
          const isRemote =
            key === 'apiConfig' || key === 'imdb' || key === 'artwork';
          let available = local !== null;

          if (isRemote) {
            available =
              key === 'artwork'
                ? artworkAvailable
                : connected && remote !== null;
          }

          const loading = isRemote ? loadingRemote : loadingLocal;
          const disabled =
            !available ||
            blocked ||
            ((key === 'mediaCover' || key === 'customState') &&
              !selection.core);
          let detail: React.ReactNode = size(measurements[key]);
          if (!available) detail = 'Not connected / unavailable';
          if (loading) detail = <LoadingIndicator size={22} />;
          return (
            <label
              key={key}
              className={`${styles.component} ${
                key === 'mediaCover' || key === 'customState' || key === 'imdb'
                  ? styles.nested
                  : ''
              }`}
            >
              <input
                type="checkbox"
                checked={selection[key]}
                disabled={disabled}
                onChange={(event) => selectComponent(key, event.target.checked)}
              />
              <span className={styles.label}>{names[key]}</span>
              <span className={styles.measure}>{detail}</span>
            </label>
          );
        })}
      </div>
      <div className={styles.estimate}>
        <div>
          <strong>Estimated selected data</strong>
          <small>
            Raw bytes measured; ZIP compression and staging space vary
          </small>
        </div>
        <strong>{size(total) + (incomplete ? ' + unknown' : '')}</strong>
      </div>
      <p className={styles.space}>
        Available Core disk space: {size(local?.freeBytes)}. Independent MV API
        validates its own capacity.
      </p>
      {insufficientSpace && (
        <p className={styles.error} role="alert">
          Not enough Core disk space for selected portable backup staging. Allow
          approximately twice the estimated data size for the temporary
          archives, checksums and final recovery ZIP.
        </p>
      )}
      <div className={styles.actions}>
        <button
          type="button"
          disabled={!hasSelection || blocked || loadingLocal || loadingRemote}
          onClick={() => beginBackup().catch(() => undefined)}
        >
          Create selected backup
        </button>
        <button
          type="button"
          disabled={blocked}
          onClick={() => fileRef.current?.click()}
        >
          Restore recovery bundle
        </button>
        <input
          ref={fileRef}
          type="file"
          accept=".zip,application/zip"
          aria-label="Select recovery bundle"
          className={styles.hidden}
          onChange={(event) => {
            const file = event.target.files?.[0];
            if (file) upload(file).catch(() => undefined);
            event.target.value = '';
          }}
        />
      </div>

      {job?.state === 'ready' && job.manifest && (
        <div className={styles.restoreBox}>
          <h3>Verified recovery bundle — select components to restore</h3>
          <p>
            Saved Core version {job.manifest.coreVersion}. All selected
            independent components must be connected.
          </p>
          {options.map((key) => (
            <label key={key} className={styles.component}>
              <input
                type="checkbox"
                checked={restoreSelection[key]}
                disabled={
                  !job.manifest?.selection[key] ||
                  ((key === 'mediaCover' || key === 'customState') &&
                    !restoreSelection.core)
                }
                onChange={(event) =>
                  setRestoreSelection((previous) => ({
                    ...previous,
                    [key]: event.target.checked,
                    ...(key === 'core' && !event.target.checked
                      ? { mediaCover: false, customState: false }
                      : {}),
                  }))
                }
              />
              {names[key]} {!job.manifest?.selection[key] && '(not in backup)'}
            </label>
          ))}
          <button
            type="button"
            disabled={busy}
            onClick={() => startRestore().catch(() => undefined)}
          >
            Restore selected components
          </button>
        </div>
      )}

      {(active || job?.state === 'completed' || job?.state === 'failed') && (
        <div className={styles.progressBox} role="status" aria-live="polite">
          <div className={styles.heading}>
            <strong>
              {job?.kind === 'restore' ? 'Restore activity' : 'Backup activity'}
            </strong>
            {active && percent == null && <LoadingIndicator size={28} />}
          </div>
          <progress
            className={styles.progress}
            max={100}
            value={percent ?? undefined}
            aria-label="Actual recovery progress"
          />
          <div className={styles.activityMeta}>
            <span>{phase}</span>
            <strong>
              {percent == null ? 'Working…' : `${String(percent)}%`}
            </strong>
          </div>
          {job && job.processedBytes > 0 && (
            <p className={styles.description}>
              Actual transferred/processed: {size(job.processedBytes)}
              {job.totalBytes > 0
                ? ` / ${size(job.totalBytes)}`
                : ' (total not supplied by component)'}
            </p>
          )}
          <ol className={styles.activity}>
            {[
              ...(job?.activity ?? []),
              ...(coreActive ? coreProgress?.activity ?? [] : []),
            ]
              .slice(-18)
              .map((line, index) => (
                <li key={String(index) + line}>{line}</li>
              ))}
          </ol>
        </div>
      )}
      {uploading && (
        <p className={styles.description}>
          Uploading:{' '}
          {uploadPercent == null ? 'Working…' : `${String(uploadPercent)}%`};
          validating archive afterwards.
        </p>
      )}
      {job?.canDownload && (
        <button
          type="button"
          disabled={saving}
          onClick={() => save().catch(() => undefined)}
        >
          {saving
            ? 'Saving recovery bundle…'
            : 'Download verified recovery ZIP'}
        </button>
      )}
      {job?.state === 'completed' && job.kind === 'restore' && (
        <div className={styles.notice}>
          Selected components have been restored.
          {job.restartApiRequired &&
            ' Restart the independent MV API service to load restored configuration.'}
          {job.restartCoreRequired && (
            <button type="button" onClick={() => restart()}>
              Restart Media Vision Core
            </button>
          )}
        </div>
      )}
      {notice && <p className={styles.notice}>{notice}</p>}
      {error && (
        <p className={styles.error} role="alert">
          {error}
        </p>
      )}
      {job?.error && (
        <p className={styles.error} role="alert">
          {job.error}
        </p>
      )}
      <p className={styles.warning}>
        Recovery archives may contain sensitive configuration and credential
        hashes; store securely. Independent restores are not atomic across
        products. Unavailable components are never silently skipped.
      </p>
    </section>
  );
}
