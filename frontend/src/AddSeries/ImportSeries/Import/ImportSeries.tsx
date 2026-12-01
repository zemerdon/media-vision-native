import { useQueryClient } from '@tanstack/react-query';
import React, { useEffect, useLayoutEffect, useMemo, useRef } from 'react';
import { useParams } from 'react-router';
import {
  setAddSeriesOption,
  useAddSeriesOption,
} from 'AddSeries/addSeriesOptionsStore';
import { SelectProvider, useSelect } from 'App/Select/SelectContext';
import Alert from 'Components/Alert';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import { matchesLibraryImportFilter } from 'Components/Table/libraryImportFilter';
import {
  isPermissiveMatchUnverified,
  UNVERIFIED_IMPORT_MATCH_WARNING,
} from 'Components/Table/libraryImportSelection';
import LibraryImportShow from 'Components/Table/LibraryImportShow';
import SyncedHorizontalScrollbar from 'Components/Table/SyncedHorizontalScrollbar';
import useLibraryImportFilter from 'Components/Table/useLibraryImportFilter';
import { kinds } from 'Helpers/Props';
import useRootFolders from 'RootFolder/useRootFolders';
import {
  getSeriesExternalIdentityKeys,
  getSeriesIdentityKey,
} from 'Series/useExistingSeries';
import useSeries from 'Series/useSeries';
import { useQualityProfilesData } from 'Settings/Profiles/Quality/useQualityProfiles';
import translate from 'Utilities/String/translate';
import ImportSeriesFooter from './ImportSeriesFooter';
import ImportSeriesSelectionController from './ImportSeriesSelectionController';
import {
  ImportSeriesItem,
  restoreImportSeriesSession,
  saveImportSeriesSession,
  startProcessing,
  UnamppedFolderItem,
  useEnsureImportSeriesItems,
  useImportSeriesItems,
} from './importSeriesStore';
import ImportSeriesSummary from './ImportSeriesSummary';
import ImportSeriesTable from './ImportSeriesTable';
import SeriesImportLookupController from './SeriesImportLookupController';

function ImportSeriesContent({
  items,
  rootFolderId,
  scrollerRef,
  horizontalScrollerRef,
}: {
  items: UnamppedFolderItem[];
  rootFolderId: number;
  scrollerRef: React.RefObject<HTMLDivElement>;
  horizontalScrollerRef: React.RefObject<HTMLDivElement>;
}) {
  const { getSelectedIds, useSelectedIds } = useSelect<ImportSeriesItem>();
  const selectedIds = useSelectedIds();
  const [filter, changeFilter] = useLibraryImportFilter('series');
  const allItems = useImportSeriesItems();
  const { data: existingSeries = [] } = useSeries();
  const existingKeys = useMemo(
    () => new Set(existingSeries.flatMap(getSeriesExternalIdentityKeys)),
    [existingSeries]
  );
  const autoStarted = useRef(false);

  useLayoutEffect(() => {
    restoreImportSeriesSession(rootFolderId);
    return () => saveImportSeriesSession(rootFolderId, getSelectedIds());
  }, [rootFolderId, getSelectedIds]);

  useEnsureImportSeriesItems(items);
  useEffect(() => {
    if (
      autoStarted.current ||
      !items.length ||
      allItems.length !== items.length
    ) {
      return;
    }

    const storedPaths = new Map(allItems.map((item) => [item.id, item.path]));

    if (items.every((item) => storedPaths.get(item.id) === item.path)) {
      autoStarted.current = true;
      startProcessing();
    }
  }, [items, allItems]);

  const folderIds = useMemo(
    () => new Set(items.map((item) => item.id)),
    [items]
  );
  const selected = useMemo(() => new Set(selectedIds), [selectedIds]);
  const byId = useMemo(
    () => new Map(allItems.map((item) => [item.id, item])),
    [allItems]
  );
  const visible = items.filter((folder) => {
    const item = byId.get(folder.id);
    return matchesLibraryImportFilter(filter, {
      processed: !!(item?.hasSearched || item?.lookupError),
      matched: !!item?.selectedSeries,
      suggested: Boolean(
        item?.selectedSeries &&
          !item.manualChoice &&
          !item.lookupHasUnresolvedIdentityConflict &&
          !item.lookupError &&
          (!item.lookupWarning ||
            item.lookupWarning === UNVERIFIED_IMPORT_MATCH_WARNING) &&
          !getSeriesExternalIdentityKeys(item.selectedSeries).some((key) =>
            existingKeys.has(key)
          ) &&
          isPermissiveMatchUnverified(
            item.selectedSeries,
            item.strictSelectedSeries,
            getSeriesIdentityKey
          )
      ),
      review:
        !item?.selectedSeries ||
        (!!item.lookupWarning &&
          item.lookupWarning !== UNVERIFIED_IMPORT_MATCH_WARNING) ||
        !!item.lookupError,
      selected: selected.has(folder.id),
    });
  });
  return (
    <>
      <ImportSeriesSelectionController folderIds={folderIds} />
      <SeriesImportLookupController />
      <ImportSeriesFooter
        show={<LibraryImportShow filter={filter} onChange={changeFilter} />}
      />
      <ImportSeriesSummary folderCount={items.length} />
      <SyncedHorizontalScrollbar targetRef={horizontalScrollerRef} />
      <ImportSeriesTable
        items={visible}
        scrollerRef={scrollerRef}
        horizontalScrollerRef={horizontalScrollerRef}
      />
    </>
  );
}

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

  useEffect(() => {
    if (
      !defaultQualityProfileId ||
      !qualityProfiles.some((p) => p.id === defaultQualityProfileId)
    ) {
      if (qualityProfiles.length)
        setAddSeriesOption('qualityProfileId', qualityProfiles[0].id);
    }
  }, [defaultQualityProfileId, qualityProfiles]);

  return (
    <SelectProvider key={rootFolderId} items={items}>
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

          {!rootFoldersError &&
          rootFoldersFetched &&
          !!unmappedFolders.length ? (
            <ImportSeriesContent
              rootFolderId={rootFolderId}
              items={items}
              scrollerRef={scrollerRef}
              horizontalScrollerRef={horizontalScrollerRef}
            />
          ) : null}
        </PageContentBody>
      </PageContent>
    </SelectProvider>
  );
}

export default ImportSeries;
