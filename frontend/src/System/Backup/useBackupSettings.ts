import {
  useManageSettings,
  useSaveSettings,
  useSettings,
} from 'Settings/useSettings';

export interface BackupSettingsModel {
  backupFolder: string;
  backupInterval: number;
  backupRetention: number;
  id: number;
}

const PATH = '/settings/backup';

export const useBackupSettings = () => {
  return useSettings<BackupSettingsModel>(PATH);
};

export const useManageBackupSettings = () => {
  return useManageSettings<BackupSettingsModel>(PATH);
};

export const useSaveBackupSettings = () => {
  return useSaveSettings<BackupSettingsModel>(PATH);
};
