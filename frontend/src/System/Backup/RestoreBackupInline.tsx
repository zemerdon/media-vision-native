/* eslint-disable react/jsx-no-bind -- Inline selectors use explicit guarded callbacks. */
import React, { useCallback, useEffect, useState } from 'react';
import { useAppValue } from 'App/appStore';
import Icon, { IconName, IconProps } from 'Components/Icon';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { icons } from 'Helpers/Props';
import { useRestart } from 'System/useSystem';
import Backup from 'typings/Backup';
import translate from 'Utilities/String/translate';
import { useRestoreBackup, useRestoreBackupUpload } from './useBackups';
import styles from './ComponentRecovery.css';
import stepStyles from './RestoreBackupSteps.css';

export type RestoreSource = 'saved' | 'upload';

interface Props {
  backups: readonly Backup[];
  source: RestoreSource;
  selectedBackupId: number | null;
  onSourceChange: (value: RestoreSource) => void;
  onSelectedBackupIdChange: (value: number | null) => void;
  onActivityChange: (active: boolean) => void;
}

function getErrorMessage(error: unknown) {
  const details = error as { responseJSON?: { message?: string } } | null;
  return details?.responseJSON?.message || translate('ErrorRestoringBackup');
}

function stepIcon(
  executing: boolean,
  completed: boolean,
  error?: unknown
): { name: IconName; kind?: IconProps['kind']; isSpinning?: boolean } {
  if (executing) return { name: icons.SPINNER, isSpinning: true };
  if (completed) return { name: icons.CHECK, kind: 'success' };
  if (error) return { name: icons.FATAL, kind: 'danger' };
  return { name: icons.PENDING };
}

/**
 * Full-width, permanently rendered Core legacy restore form.
 * No Modal, portal, implicit selection or automatic restore on source change.
 */
export default function RestoreBackupInline({
  backups,
  source,
  selectedBackupId,
  onSourceChange,
  onSelectedBackupIdChange,
  onActivityChange,
}: Props) {
  const isRestarting = useAppValue('isRestarting');
  const selected = backups.find((item) => item.id === selectedBackupId);
  const id = source === 'saved' && selected ? selected.id : 0;
  const { restoreBackupById, isRestoringBackup, restoreBackupError } =
    useRestoreBackup(id);
  const { uploadBackup, isUploadingBackup, uploadBackupError } =
    useRestoreBackupUpload();
  const { mutate: restart } = useRestart();
  const [file, setFile] = useState<File | null>(null);
  const [acknowledgedFor, setAcknowledgedFor] = useState('');
  const [isRestored, setIsRestored] = useState(false);
  const [isRestarted, setIsRestarted] = useState(false);
  const [isReloading, setIsReloading] = useState(false);
  const isRestoring = isRestoringBackup || isUploadingBackup;
  const restoreError = restoreBackupError || uploadBackupError;
  const wasRestoring = usePrevious(isRestoring);
  const wasRestarting = usePrevious(isRestarting);
  const blocked = isRestoring || isRestarting || isReloading || isRestored;
  const sourceReady = source === 'saved' ? !!selected : !!file;
  let restoreIdentity = `saved:${String(id)}`;

  if (source === 'upload') {
    restoreIdentity = file
      ? `upload:${file.name}:${String(file.size)}:${String(file.lastModified)}`
      : '';
  }

  const acknowledged =
    sourceReady &&
    restoreIdentity !== '' &&
    acknowledgedFor === restoreIdentity;
  const canRestore = sourceReady && acknowledged && !blocked;

  useEffect(() => {
    onActivityChange(blocked);
  }, [blocked, onActivityChange]);

  useEffect(() => {
    setAcknowledgedFor('');
  }, [source, selectedBackupId]);

  useEffect(() => {
    if (wasRestoring && !isRestoring && !restoreError) {
      setIsRestored(true);
      restart();
    }
  }, [isRestoring, wasRestoring, restoreError, restart]);

  useEffect(() => {
    if (wasRestarting && !isRestarting) {
      setIsRestarted(true);
      setIsReloading(true);
      window.location.reload();
    }
  }, [isRestarting, wasRestarting]);

  const restore = useCallback(() => {
    if (!canRestore) return;

    if (source === 'saved' && id > 0) {
      restoreBackupById();
    } else if (source === 'upload' && file) {
      const formData = new FormData();
      formData.append('restore', file);
      uploadBackup(formData);
    }
  }, [canRestore, source, id, restoreBackupById, file, uploadBackup]);

  return (
    <section
      id="backup-restore-options"
      className={styles.panel}
      aria-label="Restore standard Media Vision backup"
      tabIndex={-1}
    >
      <div className={styles.heading}>
        <h2>Restore standard Media Vision backup</h2>
      </div>
      <p className={styles.description}>
        Both restore sources remain visible. Choose an existing backup or upload
        a standard Media Vision ZIP. Restore and service restart happen only
        after you explicitly confirm the selected source.
      </p>
      <div className={styles.componentList}>
        <label className={styles.component}>
          <input
            type="radio"
            name="backup-restore-source"
            checked={source === 'saved'}
            disabled={blocked || backups.length === 0}
            onChange={() => {
              setAcknowledgedFor('');
              onSourceChange('saved');
            }}
          />
          <span className={styles.label}>Restore a saved backup</span>
          <span className={styles.measure}>
            {backups.length
              ? `${backups.length} available`
              : 'No saved backups'}
          </span>
        </label>
        <label className={styles.component}>
          <span className={styles.label}>Saved backup</span>
          <select
            aria-label="Saved backup to restore"
            value={selected?.id ?? ''}
            disabled={blocked || source !== 'saved' || backups.length === 0}
            onChange={(event) => {
              const value = Number(event.target.value);
              onSelectedBackupIdChange(value > 0 ? value : null);
              setAcknowledgedFor('');
            }}
          >
            <option value="">Choose a backup to restore</option>
            {backups.map((item) => (
              <option key={item.id} value={item.id}>
                {item.name}
              </option>
            ))}
          </select>
        </label>
        <label className={styles.component}>
          <input
            type="radio"
            name="backup-restore-source"
            checked={source === 'upload'}
            disabled={blocked}
            onChange={() => {
              setAcknowledgedFor('');
              onSourceChange('upload');
            }}
          />
          <span className={styles.label}>Restore an uploaded backup ZIP</span>
          <span className={styles.measure}>
            {source === 'upload' ? 'Choose a ZIP below' : 'Select to enable'}
          </span>
        </label>
        <label className={styles.component}>
          <span className={styles.label}>Backup ZIP file</span>
          <input
            type="file"
            className={styles.filePicker}
            accept=".zip,application/zip"
            aria-label="Standard backup ZIP to restore"
            disabled={blocked || source !== 'upload'}
            onChange={(event) => {
              setFile(event.target.files?.[0] ?? null);
              setAcknowledgedFor('');
            }}
          />
        </label>
      </div>
      <label className={styles.component}>
        <input
          type="checkbox"
          checked={acknowledged}
          disabled={!sourceReady || blocked}
          onChange={(event) =>
            setAcknowledgedFor(event.target.checked ? restoreIdentity : '')
          }
        />
        <span>
          I understand restoring this backup can replace current Media Vision
          settings and databases, and will restart the service.
        </span>
      </label>
      <div className={stepStyles.steps} role="status" aria-live="polite">
        <div className={stepStyles.step}>
          <div className={stepStyles.stepState}>
            <Icon
              size={20}
              {...stepIcon(isRestoring, isRestored, restoreError)}
            />
          </div>
          <span>Restore</span>
        </div>
        <div className={stepStyles.step}>
          <div className={stepStyles.stepState}>
            <Icon size={20} {...stepIcon(isRestarting, isRestarted)} />
          </div>
          <span>Restart</span>
        </div>
        <div className={stepStyles.step}>
          <div className={stepStyles.stepState}>
            <Icon size={20} {...stepIcon(isReloading, false)} />
          </div>
          <span>Reload</span>
        </div>
      </div>
      {restoreError ? (
        <p className={styles.error} role="alert">
          {getErrorMessage(restoreError)}
        </p>
      ) : null}
      <div className={styles.actions}>
        <button type="button" disabled={!canRestore} onClick={restore}>
          {isRestoring ? 'Restoring backup…' : 'Restore selected backup'}
        </button>
      </div>
      {!sourceReady && (
        <p className={styles.description}>
          Restore remains unavailable until a saved backup or uploaded ZIP is
          selected.
        </p>
      )}
    </section>
  );
}
