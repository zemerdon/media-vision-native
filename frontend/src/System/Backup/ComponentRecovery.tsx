/* eslint-disable react/jsx-no-bind -- Core component controls have explicit handlers. */
import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import { useAppValue } from 'App/appStore';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { useRestart } from 'System/useSystem';
import formatBytes from 'Utilities/Number/formatBytes';
import formatAppVersion from 'Utilities/String/formatAppVersion';
import styles from './ComponentRecovery.css';

interface Selection {
  core: boolean;
  mediaCover: boolean;
  customState: boolean;
}
interface Component {
  id: string;
  bytes: number;
  // Provided only after a component owner measures its own compression.
  compressedBytes?: number | null;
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
};
const names: Record<keyof Selection, string> = {
  core: 'Core database and configuration',
  mediaCover: 'MediaCover — cached posters and local artwork',
  customState: 'Persistent custom application data',
};
const options: (keyof Selection)[] = ['core', 'mediaCover', 'customState'];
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
  const isRestarting = useAppValue('isRestarting');
  const wasRestarting = usePrevious(isRestarting);
  const handledRestore = useRef<string | null>(null);
  const reloadAfterRestart = useRef(false);
  const [selection, setSelection] = useState<Selection>(defaults);
  const [restoreSelection, setRestoreSelection] = useState<Selection>({
    core: false,
    mediaCover: false,
    customState: false,
  });
  const [local, setLocal] = useState<Inventory | null>(null);
  const [loadingLocal, setLoadingLocal] = useState(true);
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
    setError('');

    try {
      setLocal(await call<Inventory>('/components'));
    } catch {
      setLocal(null);
      setError('Could not measure Media Vision component sizes.');
    } finally {
      setLoadingLocal(false);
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

    return result;
  }, [local]);

  const compressedMeasurements = useMemo(() => {
    const result: Partial<Record<keyof Selection, number>> = {};

    const add = (key: keyof Selection, value?: number | null) => {
      if (typeof value === 'number' && Number.isFinite(value) && value >= 0) {
        result[key] = value;
      }
    };

    for (const item of local?.components ?? []) {
      if (item.id === 'core' || item.id === 'mediaCover') {
        add(item.id, item.compressedBytes);
      }

      if (item.id === 'custom') add('customState', item.compressedBytes);
    }

    return result;
  }, [local]);

  const isComponentAvailable = useCallback(
    (key: keyof Selection): boolean => {
      const id = key === 'customState' ? 'custom' : key;
      return (
        local?.components?.some(
          (item) => item.id === id && item.available !== false
        ) ?? false
      );
    },
    [local]
  );

  // Only Core-owned local data is selectable. A historical bundle that
  // contains API or MVArtwork still validates, but cannot restore those
  // independent products from Media Vision's Backup page.
  const isRestoreDestinationAvailable = useCallback(
    (_key: keyof Selection): boolean => local !== null,
    [local]
  );

  const total = options.reduce(
    (sum, key) => sum + (selection[key] ? measurements[key] ?? 0 : 0),
    0
  );
  const incomplete = options.some(
    (key) => selection[key] && measurements[key] === undefined
  );
  const compressedTotal = options.reduce(
    (sum, key) => sum + (selection[key] ? compressedMeasurements[key] ?? 0 : 0),
    0
  );
  const compressedIncomplete = options.some(
    (key) => selection[key] && compressedMeasurements[key] === undefined
  );
  const hasCompressedEstimate = options.some(
    (key) => selection[key] && compressedMeasurements[key] !== undefined
  );
  let compressedLabel: React.ReactNode = 'Unavailable';

  if (!compressedIncomplete) {
    compressedLabel = hasCompressedEstimate ? size(compressedTotal) : size(0);
  } else if (hasCompressedEstimate) {
    compressedLabel = <>{size(compressedTotal)} + unknown</>;
  }

  const hasSelection = selection.core;
  const localFreeBytes = local?.freeBytes ?? 0;
  // Server-side recovery makes a SQLite snapshot, Core ZIP and outer
  // bundle. Keep the conservative raw-data staging check.
  const insufficientSpace =
    !!local && !incomplete && total > 0 && localFreeBytes < total * 2;
  // Direct browser export does not store the outer ZIP on Core, but it
  // still needs space for a consistent SQLite snapshot and Core ZIP.
  const exportStagingBytes =
    (measurements.core ?? 0) +
    (compressedIncomplete ? total : compressedTotal) * 2 +
    256 * 1024 * 1024;
  const exportInsufficientSpace =
    !!local && localFreeBytes < exportStagingBytes;
  const active = job?.state === 'running' || uploading;
  const blocked = busy || saving || active;
  const invalidBackupSelection = options.some(
    (key) => selection[key] && !isComponentAvailable(key)
  );
  const restoreReady =
    job?.kind === 'restore' && job.state === 'ready' && !!job.manifest;
  const validRestoreSelection = options.some(
    (key) =>
      restoreSelection[key] &&
      !!job?.manifest?.selection[key] &&
      isRestoreDestinationAvailable(key)
  );
  const invalidRestoreSelection = options.some(
    (key) =>
      restoreSelection[key] &&
      (!job?.manifest?.selection[key] || !isRestoreDestinationAvailable(key))
  );
  const canRestore =
    restoreReady &&
    validRestoreSelection &&
    !invalidRestoreSelection &&
    !blocked;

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
        'Backup cannot start. Check available Media Vision staging space.'
      );
    } finally {
      setBusy(false);
    }
  }, [selection]);

  const beginBrowserExport = useCallback(async () => {
    if (!selection.core) return;
    setBusy(true);
    setError('');
    setNotice('');
    setCoreProgress(null);

    try {
      setJob(await call<Job>('/bundle/export', selection));
      setNotice(
        'Preparing a consistent Media Vision ZIP. When ready, download it to your computer.'
      );
    } catch {
      setError(
        'Browser export could not start. A consistent Core snapshot still needs temporary disk space.'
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
      // Verified upload never implies permission to restore components.
      setRestoreSelection({
        core: false,
        mediaCover: false,
        customState: false,
      });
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
    if (!job?.id || !canRestore) return;

    setBusy(true);
    setError('');

    try {
      setJob(await call<Job>(`/bundle/${job.id}/restore`, restoreSelection));
    } catch {
      setError(
        'Could not start Core restore. Verify the source archive and selections.'
      );
    } finally {
      setBusy(false);
    }
  }, [job?.id, canRestore, restoreSelection]);

  useEffect(() => {
    if (
      !job?.id ||
      job.kind !== 'restore' ||
      job.state !== 'completed' ||
      handledRestore.current === job.id
    ) {
      return;
    }

    handledRestore.current = job.id;

    if (job.restartCoreRequired) {
      reloadAfterRestart.current = true;
      setNotice('Restore complete. Restarting Media Vision and reloading…');
      restart();
    } else {
      setNotice('Restore complete. Reloading Media Vision…');
      window.location.reload();
    }
  }, [job?.id, job?.kind, job?.state, job?.restartCoreRequired, restart]);

  useEffect(() => {
    if (
      reloadAfterRestart.current &&
      wasRestarting === true &&
      isRestarting === false
    ) {
      reloadAfterRestart.current = false;
      window.location.reload();
    }
  }, [isRestarting, wasRestarting]);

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
        <h2>Media Vision Backup</h2>
        <button
          type="button"
          disabled={blocked || loadingLocal}
          onClick={() => refresh().catch(() => undefined)}
        >
          Refresh component sizes
        </button>
      </div>
      <p className={styles.description}>
        Back up Media Vision's Core database, cached posters and persistent
        custom data. API and MVArtwork backups belong in their own applications.
      </p>

      <div className={styles.componentList}>
        {options.map((key) => {
          const available = isComponentAvailable(key);
          const loading = loadingLocal;
          const disabled =
            !available ||
            blocked ||
            ((key === 'mediaCover' || key === 'customState') &&
              !selection.core);
          let detail: React.ReactNode = (
            <span className={styles.sizePair}>
              <span>Uncompressed: {size(measurements[key])}</span>
              <span>
                Estimated ZIP:{' '}
                {compressedMeasurements[key] === undefined ? (
                  'Unavailable'
                ) : (
                  <>{size(compressedMeasurements[key])}</>
                )}
              </span>
            </span>
          );

          if (!available) {
            detail = 'Media Vision component inventory unavailable';
          }

          if (
            (key === 'mediaCover' || key === 'customState') &&
            !selection.core &&
            available
          ) {
            detail = 'Select Core first';
          }

          if (loading) detail = <LoadingIndicator size={22} />;
          return (
            <label
              key={key}
              className={`${styles.component} ${
                key === 'mediaCover' || key === 'customState'
                  ? styles.nested
                  : ''
              }`}
            >
              <input
                type="checkbox"
                aria-label={names[key]}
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
          <strong>Uncompressed selected data</strong>
          <small>Measured file sizes before compression</small>
        </div>
        <strong>{size(total) + (incomplete ? ' + unknown' : '')}</strong>
        <div>
          <strong>Estimated compressed ZIP</strong>
          <small>
            Sampled DEFLATE projection, not a guaranteed backup size
          </small>
        </div>
        <strong>{compressedLabel}</strong>
      </div>
      <p className={styles.space}>
        ZIP estimates use bounded, read-only samples. Actual compressed sizes
        can differ because of database snapshots and ZIP metadata.
      </p>
      <p className={styles.space}>
        Available Media Vision disk space: {size(local?.freeBytes)}.
      </p>
      {insufficientSpace && (
        <p className={styles.error} role="alert">
          Not enough disk space to stage the final recovery ZIP on Media Vision.
          Save directly to your computer instead, provided the SQLite snapshot
          and one compressed Core ZIP can still fit temporarily.
        </p>
      )}
      {exportInsufficientSpace && (
        <p className={styles.error} role="alert">
          Even direct export needs temporary space for a consistent SQLite
          snapshot and one compressed Core archive. Free some Core disk space
          before exporting.
        </p>
      )}
      <div className={styles.actions}>
        <button
          type="button"
          className={styles.primaryAction}
          disabled={
            !hasSelection ||
            blocked ||
            loadingLocal ||
            incomplete ||
            insufficientSpace ||
            invalidBackupSelection
          }
          onClick={() => beginBackup().catch(() => undefined)}
        >
          Create backup on Media Vision
        </button>
        <button
          type="button"
          disabled={
            !hasSelection ||
            blocked ||
            loadingLocal ||
            incomplete ||
            exportInsufficientSpace ||
            invalidBackupSelection
          }
          onClick={() => beginBrowserExport().catch(() => undefined)}
        >
          Export directly to my computer
        </button>
        <button
          type="button"
          disabled={!job?.canDownload || saving || active}
          onClick={() => save().catch(() => undefined)}
        >
          {saving ? 'Saving recovery bundle…' : 'Download prepared ZIP'}
        </button>
      </div>
      <p className={styles.description}>
        Browser export skips storing the final recovery ZIP on Media Vision. Its
        consistent database snapshot and one Core ZIP still use temporary space
        until the export expires. On browsers without direct file streaming,
        smaller downloads may be buffered in browser memory.
      </p>

      <div className={styles.restoreBox} id="backup-portable-restore">
        <div className={styles.heading}>
          <h3>Restore portable recovery bundle</h3>
          <button
            type="button"
            disabled={blocked}
            onClick={() => fileRef.current?.click()}
          >
            Upload and verify recovery ZIP
          </button>
        </div>
        <input
          ref={fileRef}
          type="file"
          accept=".zip,application/zip"
          aria-label="Select recovery bundle"
          className={styles.hidden}
          disabled={blocked}
          onChange={(event) => {
            const file = event.target.files?.[0];
            if (file) upload(file).catch(() => undefined);
            event.target.value = '';
          }}
        />
        <p>
          {restoreReady && job?.manifest
            ? `Verified bundle from Core ${formatAppVersion(
                job.manifest.coreVersion
              )}. Choose which available components to restore.`
            : 'Upload a verified portable recovery ZIP to enable these options.'}
        </p>
        <div className={styles.componentList}>
          {options.map((key) => {
            const inArchive = !!job?.manifest?.selection[key];
            const available = isRestoreDestinationAvailable(key);
            const requiredCore =
              (key === 'mediaCover' || key === 'customState') &&
              !restoreSelection.core;
            const disabled =
              !restoreReady ||
              !inArchive ||
              !available ||
              requiredCore ||
              blocked;
            let reason = 'Ready to restore';
            if (!restoreReady) reason = 'Upload and verify a ZIP first';
            else if (!inArchive) reason = 'Not included in backup';
            else if (!available) reason = 'Destination unavailable';
            else if (requiredCore) reason = 'Select Core first';
            else if (blocked) reason = 'Recovery in progress';
            return (
              <label
                key={key}
                className={
                  styles.component + (disabled ? ` ${styles.unavailable}` : '')
                }
              >
                <input
                  type="checkbox"
                  checked={restoreSelection[key]}
                  disabled={disabled}
                  onChange={(event) => {
                    setRestoreSelection((previous) => ({
                      ...previous,
                      [key]: event.target.checked,
                      ...(key === 'core' && !event.target.checked
                        ? { mediaCover: false, customState: false }
                        : {}),
                    }));
                  }}
                />
                <span className={styles.label}>{names[key]}</span>
                <span className={styles.measure}>{reason}</span>
              </label>
            );
          })}
        </div>
        <p className={styles.warning}>
          Restoring replaces selected Core settings and data. Verify the ZIP and
          your media mounts before continuing. Once the restore finishes, Media
          Vision restarts and reloads automatically.
        </p>
        <div className={styles.actions}>
          <button
            type="button"
            className={styles.primaryAction}
            disabled={!canRestore}
            onClick={() => startRestore().catch(() => undefined)}
          >
            Restore selected components
          </button>
        </div>
      </div>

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
      {job?.state === 'completed' && job.kind === 'restore' && (
        <div className={styles.notice}>
          Selected components have been restored.
          {job.restartCoreRequired &&
            ' Media Vision is restarting; this page reloads automatically.'}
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
        Recovery archives may contain sensitive Media Vision configuration,
        including credentials; store the downloaded ZIP securely. Only verified
        and explicitly selected Core components will be restored.
      </p>
    </section>
  );
}
