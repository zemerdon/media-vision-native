import { useMutation, useQueryClient } from '@tanstack/react-query';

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
  action: 'preview' | 'import',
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

export const useImportNativeBackup = () => {
  const queryClient = useQueryClient();

  const mutation = useMutation<NativeBackupImportResult, Error, FormData>({
    mutationFn: (formData) =>
      uploadNativeBackup<NativeBackupImportResult>('import', formData),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['/system/backup'] });
      queryClient.invalidateQueries({ queryKey: ['/customFilter'] });
      queryClient.invalidateQueries({ queryKey: ['/releaseprofile'] });
      queryClient.invalidateQueries({
        queryKey: ['/api/v3/movie/releaseprofile'],
      });
    },
  });

  return {
    importBackup: mutation.mutate,
    result: mutation.data,
    isImporting: mutation.isPending,
    importError: mutation.error,
    resetImport: mutation.reset,
  };
};
