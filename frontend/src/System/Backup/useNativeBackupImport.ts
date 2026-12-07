import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useRef, useState } from 'react';

export interface NativeBackupImportSection {
  name: string;
  sourceCount: number;
  supported: boolean;
  note?: string;
}

export interface NativeBackupRootPathMapping {
  rootFolderId: number;
  sourcePath: string;
  targetPath: string;
  targetPathExists: boolean;
}

export interface NativeBackupIdentityReviewItem {
  title: string;
  imdbId?: string;
  providerId: number;
  reason: string;
}

export interface NativeBackupIdentitySummary {
  total: number;
  imdbPresent: number;
  imdbMissing: number;
  imdbInvalid: number;
  duplicateImdb: number;
  duplicateProvider: number;
  folderYearConflict: number;
  folderYearWarnings: {
    title: string;
    providerId: number;
    folderYear: number;
    metadataYear: number;
  }[];
  reviewCount: number;
  reviewItems: NativeBackupIdentityReviewItem[];
}

export interface NativeBackupImportPreview {
  source: string;
  target: string;
  sourceSha256: string;
  sourceVersion?: string;
  sourceMigrationVersion: number;
  sourceDatabaseHealthy: boolean;
  canImport: boolean;
  skippedItems: number;
  overwriteTarget: boolean;
  existingTargetRecords: number;
  identitySummary: NativeBackupIdentitySummary;
  sections: NativeBackupImportSection[];
  rootFolders: NativeBackupRootPathMapping[];
  warnings: string[];
  blockingReasons: string[];
}

export interface NativeBackupImportJob {
  jobId: string;
  source: 'Sonarr' | 'Radarr';
  target: 'Series' | 'Movies';
  state: 'queued' | 'running' | 'completed' | 'failed' | 'interrupted';
  phase: string;
  percent: number | null;
  updatedUtc: string;
  message?: string;
  result?: NativeBackupImportResult;
}

export interface NativeBackupImportResult {
  source: string;
  target: string;
  restartRequired: boolean;
  importedItems: number;
  skippedItems: number;
  warnings: string[];
}

export function createNativeBackupFormData(
  file: File,
  rootPathMappings: readonly NativeBackupRootPathMapping[],
  sourceManager: 'Sonarr' | 'Radarr',
  includeProviders: boolean,
  includeConfiguration: boolean,
  sourceSha256?: string,
  confirmed = false,
  overwriteConfirmation?: string,
  identityReviewed = false,
  includeTags = false,
  importMode: 'selective' | 'replace' = 'replace',
  selectOverviewFilters = false,
  selectReleaseProfiles = false,
  selectTagDefinitions = false,
  selectDelayProfiles = false
) {
  const formData = new FormData();
  formData.append('backup', file);
  formData.append('sourceManager', sourceManager);
  formData.append('includeProviders', String(includeProviders));
  formData.append('includeConfiguration', String(includeConfiguration));
  formData.append('includeTags', String(includeTags));
  formData.append('overwriteTarget', String(importMode === 'replace'));
  formData.append(
    'selectOverviewFilters',
    String(importMode === 'selective' && selectOverviewFilters)
  );
  formData.append(
    'selectReleaseProfiles',
    String(importMode === 'selective' && selectReleaseProfiles)
  );
  formData.append(
    'selectTagDefinitions',
    String(importMode === 'selective' && selectTagDefinitions)
  );
  formData.append(
    'selectDelayProfiles',
    String(importMode === 'selective' && selectDelayProfiles)
  );
  formData.append('identityReviewed', String(identityReviewed));

  if (overwriteConfirmation) {
    formData.append('overwriteConfirmation', overwriteConfirmation);
  }

  if (sourceSha256) {
    formData.append('sourceSha256', sourceSha256);
  }

  if (confirmed) {
    formData.append('confirmed', 'true');
  }

  if (rootPathMappings.length) {
    formData.append(
      'rootPathMappings',
      JSON.stringify(
        rootPathMappings.map(({ rootFolderId, sourcePath, targetPath }) => ({
          rootFolderId,
          sourcePath,
          targetPath,
        }))
      )
    );
  }

  return formData;
}

async function uploadNativeBackup<T>(
  action: 'preview' | 'import' | 'start',
  formData: FormData
): Promise<T> {
  const response = await fetch(
    `${window.MediaVision.urlBase}/api/v5/system/backup/native/${action}`,
    {
      method: 'POST',
      headers: {
        'X-Api-Key': window.MediaVision.apiKey,
        'X-MediaVision-Client': 'MediaVision',
      },
      body: formData,
    }
  );

  if (!response.ok) {
    let message = `Native backup ${action} failed (${response.status})`;

    try {
      const payload = (await response.json()) as {
        message?: string;
        error?: string;
      };

      message = payload.message || payload.error || message;
    } catch {
      // Keep the status-based fallback.
    }

    throw new Error(message);
  }

  return response.json();
}

export const usePreviewNativeBackup = () => {
  const mutation = useMutation<NativeBackupImportPreview, Error, FormData>({
    mutationFn: (formData) =>
      uploadNativeBackup<NativeBackupImportPreview>('preview', formData),
  });

  return {
    previewBackup: mutation.mutate,
    preview: mutation.data,
    isPreviewing: mutation.isPending,
    previewError: mutation.error,
    resetPreview: mutation.reset,
  };
};

// A native import is NOT tied to the upload HTTP connection: the server
// retains a recoverable job receipt and runs the migration independently.
async function readNativeBackupJob(
  url: string
): Promise<NativeBackupImportJob | null> {
  const response = await fetch(url, {
    headers: {
      'X-Api-Key': window.MediaVision.apiKey,
      'X-MediaVision-Client': 'MediaVision',
    },
  });

  if (response.status === 404) {
    return null;
  }

  if (!response.ok) {
    throw new Error(
      `Unable to retrieve native import status (${response.status})`
    );
  }

  return response.json();
}

export const useImportNativeBackup = (sourceManager: 'Sonarr' | 'Radarr') => {
  const queryClient = useQueryClient();
  const stableRequestId = useRef<string | null>(null);
  const [jobId, setJobId] = useState<string | undefined>();
  const [dismissed, setDismissed] = useState(false);

  const latest = useQuery({
    queryKey: ['native-import-latest', sourceManager],
    queryFn: () =>
      readNativeBackupJob(
        `${window.MediaVision.urlBase}/api/v5/system/backup/native/latest?sourceManager=${sourceManager}`
      ),
    retry: false,
    staleTime: 0,
  });

  useEffect(() => {
    if (
      !jobId &&
      !dismissed &&
      latest.data &&
      ['queued', 'running', 'interrupted'].includes(latest.data.state)
    ) {
      setJobId(latest.data.jobId);
    }
  }, [jobId, dismissed, latest.data]);

  const jobQuery = useQuery({
    queryKey: ['native-import-job', jobId],
    queryFn: () =>
      readNativeBackupJob(
        `${window.MediaVision.urlBase}/api/v5/system/backup/native/job/${jobId}`
      ),
    enabled: !!jobId,
    refetchInterval: (query) => {
      const state = query.state.data?.state;
      return !state || state === 'queued' || state === 'running' ? 2000 : false;
    },
    retry: 1,
  });

  const mutation = useMutation<NativeBackupImportJob, Error, FormData>({
    mutationFn: (formData) => {
      if (!formData.has('requestId')) {
        if (!stableRequestId.current) {
          stableRequestId.current = window.crypto.randomUUID();
        }

        formData.append('requestId', stableRequestId.current);
      }

      return uploadNativeBackup<NativeBackupImportJob>('start', formData);
    },
    onSuccess: (job) => {
      setDismissed(false);
      setJobId(job.jobId);
    },
  });

  const job = jobQuery.data;

  useEffect(() => {
    if (job?.state !== 'completed') {
      return;
    }

    queryClient.invalidateQueries({ queryKey: ['/system/backup'] });
    queryClient.invalidateQueries({ queryKey: ['/customFilter'] });
    queryClient.invalidateQueries({ queryKey: ['/releaseprofile'] });
    queryClient.invalidateQueries({
      queryKey: ['/api/v3/movie/releaseprofile'],
    });
  }, [job?.state, queryClient]);

  const isRunning = job?.state === 'queued' || job?.state === 'running';
  const importError =
    mutation.error ||
    jobQuery.error ||
    (job?.state === 'failed' || job?.state === 'interrupted'
      ? new Error(
          job.message ||
            'Import status is uncertain. Inspect the target before retrying.'
        )
      : null);

  return {
    importBackup: mutation.mutate,
    result: job?.state === 'completed' ? job.result : undefined,
    isImporting: mutation.isPending || isRunning,
    importError,
    importProgress: job,
    resetImport: () => {
      mutation.reset();
      stableRequestId.current = null;
      setJobId(undefined);
      setDismissed(true);
    },
  };
};
