import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { useManageSettings, useSaveSettings } from 'Settings/useSettings';

export interface UpdateSettings {
  branch: string;
  updateAutomatically: boolean;
}

const useUpdateSettings = () => {
  return useApiQuery<UpdateSettings>({
    path: '/settings/update',
  });
};

export default useUpdateSettings;

export const useManageUpdateSettings = () => {
  return useManageSettings<UpdateSettings>('/settings/update');
};

export const useSaveUpdateSettings = () => {
  return useSaveSettings<UpdateSettings>('/settings/update');
};
