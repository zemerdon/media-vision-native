import useApiQuery from 'Helpers/Hooks/useApiQuery';

export type UpdateState =
  | 'idle'
  | 'running'
  | 'completed'
  | 'failed'
  | 'rolledBack'
  | 'interrupted'
  | 'unknown';

export interface NativeUpdateProgress {
  state: UpdateState;
  stage?: string;
  targetVersion?: string;
  startedUtc?: string;
  updatedUtc?: string;
  processId: number;
  processRunning: boolean;
  requiresRecovery?: boolean;
  owner?: string;
  processedBytes: number;
  totalBytes: number;
}

interface BackupProgress {
  state: string;
  phase: string;
  processedBytes: number;
  totalBytes: number;
  updatedUtc: string;
}

export interface NativeUpdateStatus {
  progress: NativeUpdateProgress;
  observedUtc?: string;
  backup?: BackupProgress;
}

export function isTerminalUpdate(state?: UpdateState): boolean {
  return (
    state === 'completed' ||
    state === 'failed' ||
    state === 'interrupted' ||
    state === 'rolledBack'
  );
}

export function useNativeUpdateProgress() {
  return useApiQuery<NativeUpdateStatus>({
    path: '/update/progress',
    cache: 'no-store',
    timeout: 8000,
    queryOptions: {
      retry: false,
      refetchInterval: 2000,
      staleTime: 0,
      refetchOnMount: 'always',
      refetchOnWindowFocus: true,
      refetchIntervalInBackground: true,
    },
  });
}

export function updateProgressDetails(status: NativeUpdateStatus) {
  const { progress, backup } = status;
  // Do not reuse a completed or older unrelated backup snapshot.
  const activeBackup =
    progress.state === 'running' &&
    progress.stage === 'Creating optional pre-update backup' &&
    backup?.state === 'running' &&
    Date.parse(backup.updatedUtc) >= Date.parse(progress.updatedUtc || '')
      ? backup
      : undefined;
  const total = activeBackup?.totalBytes ?? progress.totalBytes;
  const processed = activeBackup?.processedBytes ?? progress.processedBytes;
  return {
    stage: activeBackup?.phase || progress.stage,
    updatedUtc: activeBackup?.updatedUtc || progress.updatedUtc,
    total,
    processed,
    percent:
      total > 0
        ? Math.min(100, Math.max(0, Math.floor((processed * 100) / total)))
        : null,
  };
}
