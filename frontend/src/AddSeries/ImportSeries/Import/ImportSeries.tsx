import { useQueryClient } from '@tanstack/react-query';
import React, { useEffect, useMemo, useRef } from 'react';
import { useParams } from 'react-router';
import {
  setAddSeriesOption,
  useAddSeriesOption,
} from 'AddSeries/addSeriesOptionsStore';
import { SelectProvider } from 'App/Select/SelectContext';
import Alert from 'Components/Alert';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import SyncedHorizontalScrollbar from 'Components/Table/SyncedHorizontalScrollbar';
import { kinds } from 'Helpers/Props';
import useRootFolders from 'RootFolder/useRootFolders';
import { useQualityProfilesData } from 'Settings/Profiles/Quality/useQualityProfiles';
import translate from 'Utilities/String/translate';
import ImportSeriesFooter from './ImportSeriesFooter';
import ImportSeriesSelectionController from './ImportSeriesSelectionController';
import { clearImportSeries } from './importSeriesStore';
import ImportSeriesSummary from './ImportSeriesSummary';
import ImportSeriesTable from './ImportSeriesTable';
import SeriesImportLookupController from './SeriesImportLookupController';

function ImportSeries() {
  const { rootFolderId: rootFolderIdString = '' } = useParams<{
    rootFolderId: string;
  }>();
  const rootFolderId = parseInt(rootFolderIdString);
  const queryClient = useQueryClient();

  // The general Series query stays cached for up to five minutes. Import
  // identity checks must always start with a fresh server-authoritative
  // Series list so a recently removed title is not falsely "already added".
  useEffect(() => {
    queryClient.invalidateQueries({ queryKey: ['/series'] });
  }, [queryClient, rootFolderId]);

  const {
    isFetching: rootFoldersFetching,
    isFetched: rootFoldersFetched,
    error: rootFoldersError,
    data: rootFolders,
  } = useRootFolders();

  const { path, unmappedFolders } = useMemo(() => {
    const rootFolder = rootFolders.find((r) => r.id === rootFolderId);

    return {
      path: rootFolder?.path ?? '',
      unmappedFolders:
        rootFolder?.unmappedFolders.map((unmappedFolders) => {
          return {
            ...unmappedFolders,
            id: unmappedFolders.name,
          };
        }) ?? [],
    };
  }, [rootFolders, rootFolderId]);

  const qualityProfiles = useQualityProfilesData();

  const defaultQualityProfileId = useAddSeriesOption('qualityProfileId');

  const scrollerRef = useRef<HTMLDivElement>(null);
  const horizontalScrollerRef = useRef<HTMLDivElement>(null);

  const items = useMemo(() => {
    return unmappedFolders.map((unmappedFolder) => {
      return {
        ...unmappedFolder,
        id: unmappedFolder.name,
      };
    });
  }, [unmappedFolders]);

  const folderIds = useMemo(
    () => new Set(items.map((item) => item.id)),
    [items]
  );

  useEffect(() => {
    return () => {
      clearImportSeries();
    };
  }, [rootFolderId]);

  useEffect(() => {
    if (
      !defaultQualityProfileId ||
      !qualityProfiles.some((p) => p.id === defaultQualityProfileId)
    ) {
      setAddSeriesOption('qualityProfileId', qualityProfiles[0].id);
    }
  }, [defaultQualityProfileId, qualityProfiles]);

  return (
    <SelectProvider items={items}>
      <PageContent title={translate('ImportSeries')}>
        <PageContentBody ref={scrollerRef}>
          {rootFoldersFetching ? <LoadingIndicator /> : null}

          {!rootFoldersFetching && !!rootFoldersError ? (
            <Alert kind={kinds.DANGER}>
              {translate('RootFoldersLoadError')}
            </Alert>
          ) : null}

          {!rootFoldersFetching &&
          !rootFoldersError &&
          rootFoldersFetched &&
          !unmappedFolders.length ? (
            <Alert kind={kinds.INFO}>
              {translate('AllSeriesInRootFolderHaveBeenImported', { path })}
            </Alert>
          ) : null}

          {!rootFoldersFetching &&
          !rootFoldersError &&
          rootFoldersFetched &&
          !!unmappedFolders.length ? (
            <>
              <ImportSeriesSelectionController
                key={rootFolderId}
                folderIds={folderIds}
              />
              <SeriesImportLookupController />
              <ImportSeriesFooter />
              <ImportSeriesSummary folderCount={items.length} />
              <SyncedHorizontalScrollbar targetRef={horizontalScrollerRef} />
              <ImportSeriesTable
                items={items}
                scrollerRef={scrollerRef}
                horizontalScrollerRef={horizontalScrollerRef}
              />
            </>
          ) : null}
        </PageContentBody>
      </PageContent>
    </SelectProvider>
  );
}

export default ImportSeries;
