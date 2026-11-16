import ModelBase from 'App/ModelBase';
import {
  useDeleteProvider,
  useManageProviderSettings,
  useProviderSettings,
} from 'Settings/useProviderSettings';
import { useRemotePathMappingApi } from './RemotePathMappingApiContext';

export interface RemotePathMappingModel extends ModelBase {
  host: string;
  localPath: string;
  remotePath: string;
}

const NEW_REMOTE_PATH_MAPPING: RemotePathMappingModel = {
  id: 0,
  host: '',
  remotePath: '',
  localPath: '',
};

export const useRemotePathMapping = () => {};

export const useRemotePathMappings = () => {
  const { path, apiRoot } = useRemotePathMappingApi();
  return useProviderSettings<RemotePathMappingModel>({ apiRoot, path });
};

export const useManageRemotePathMappings = (id: number) => {
  const { path, apiRoot } = useRemotePathMappingApi();

  return useManageProviderSettings<RemotePathMappingModel>(
    id,
    NEW_REMOTE_PATH_MAPPING,
    path,
    apiRoot
  );
};

export const useDeleteRemotePathMapping = (id: number) => {
  const { path, apiRoot } = useRemotePathMappingApi();
  const result = useDeleteProvider<RemotePathMappingModel>(id, path, apiRoot);

  return {
    ...result,
    deleteRemotePathMapping: result.deleteProvider,
  };
};
