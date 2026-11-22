import ModelBase from 'App/ModelBase';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import Quality from 'Quality/Quality';
import {
  useDeleteProvider,
  useManageProviderSettings,
  useProviderSettings,
} from 'Settings/useProviderSettings';
import translate from 'Utilities/String/translate';
import { useQualityProfileApiContext } from './QualityProfileApiContext';

export interface QualityProfileFormatItem {
  format: number;
  name: string;
  score: number;
}

export interface QualityProfileQualityItem {
  quality: Quality;
  allowed: boolean;
  minSize: number | null;
  maxSize: number | null;
  preferredSize: number | null;
}

export interface QualityProfileGroup {
  id: number;
  items: QualityProfileQualityItem[];
  allowed: boolean;
  name: string;
}

export type QualityProfileItems = (
  | QualityProfileQualityItem
  | QualityProfileGroup
)[];

export interface QualityProfileModel extends ModelBase {
  // Only populated by the independent Movie qualityprofile endpoint.
  languageId?: number;
  name: string;
  upgradeAllowed: boolean;
  cutoff: number;
  items: QualityProfileItems;
  minFormatScore: number;
  cutoffFormatScore: number;
  minUpgradeFormatScore: number;
  formatItems: QualityProfileFormatItem[];
}

export const useQualityProfile = (id: number | undefined) => {
  const { data } = useQualityProfiles();

  if (id === undefined) {
    return undefined;
  }

  return data.find((profile) => profile.id === id);
};

export const useQualityProfilesData = () => {
  const { data } = useQualityProfiles();

  return data;
};

export const useQualityProfiles = () => {
  const { apiRoot, path } = useQualityProfileApiContext();

  return useProviderSettings<QualityProfileModel>({
    apiRoot,
    path,
  });
};

export const useManageQualityProfile = (
  id: number | undefined,
  cloneId: number | undefined
) => {
  const { apiRoot, path } = useQualityProfileApiContext();
  const { schema, isSchemaLoading, isSchemaFetched, schemaError } =
    useQualityProfileSchema(cloneId == null);

  const profile = useQualityProfile(cloneId);

  if (cloneId && !profile) {
    throw new Error(`Quality Profile with ID ${cloneId} not found`);
  }

  const manage = useManageProviderSettings<QualityProfileModel>(
    id,
    cloneId && profile
      ? {
          ...profile,
          id: 0,
          name: translate('DefaultNameCopiedProfile', {
            name: profile.name,
          }),
        }
      : schema,
    path,
    apiRoot
  );

  return {
    ...manage,
    isSchemaLoading: cloneId ? false : isSchemaLoading,
    isSchemaFetched: cloneId ? true : isSchemaFetched,
    schemaError: cloneId ? undefined : schemaError,
  };
};

export const useDeleteQualityProfile = (id: number) => {
  const { apiRoot, path } = useQualityProfileApiContext();
  const result = useDeleteProvider<QualityProfileModel>(id, path, apiRoot);

  return {
    ...result,
    deleteQualityProfile: result.deleteProvider,
  };
};

export const useQualityProfileSchema = (enabled: boolean) => {
  const { apiRoot, path } = useQualityProfileApiContext();
  const { isLoading, isFetched, error, data } =
    useApiQuery<QualityProfileModel>({
      apiRoot,
      path: `${path}/schema`,
      queryOptions: {
        enabled,
      },
    });

  return {
    isSchemaLoading: isLoading,
    isSchemaFetched: isFetched,
    schemaError: error,
    schema: data ?? ({} as QualityProfileModel),
  };
};
