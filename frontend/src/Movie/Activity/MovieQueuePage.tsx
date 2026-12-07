import React, { useCallback, useState } from 'react';
import QueueRemovalOptions, {
  defaultQueueRemovalOptions,
} from 'Activity/Queue/QueueRemovalOptions';
import { QueueRemovalModal } from 'Activity/Queue/RemoveQueueItemModal';
import { SelectProvider, useSelect } from 'App/Select/SelectContext';
import Alert from 'Components/Alert';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableOptionsModalWrapper from 'Components/Table/TableOptions/TableOptionsModalWrapper';
import { align, icons, kinds } from 'Helpers/Props';
import { CheckInputChanged } from 'typings/inputs';
import { TableOptionsChangePayload } from 'typings/Table';
import translate from 'Utilities/String/translate';
import { MovieQueueItem } from './MovieActivity';
import MovieQueueRow from './MovieQueueRow';
import { useMovieQueue, useRemoveMovieQueueItems } from './useMovieActivity';

const defaultColumns: Column[] = [
  { name: 'movie', label: () => translate('Movie'), isVisible: true },
  { name: 'release', label: () => translate('SourceTitle'), isVisible: true },
  {
    name: 'downloadClient',
    label: () => translate('DownloadClient'),
    isVisible: true,
  },
  { name: 'category', label: () => translate('Category'), isVisible: true },
  { name: 'size', label: () => translate('Size'), isVisible: true },
  { name: 'progress', label: () => translate('Progress'), isVisible: true },
  { name: 'status', label: () => translate('Status'), isVisible: true },
  { name: 'actions', label: '', isVisible: true, isModifiable: 'disabled' },
];

function MovieQueueContent() {
  const queue = useMovieQueue();
  const [columns, setColumns] = useState(defaultColumns);
  const [isConfirmRemoveOpen, setIsConfirmRemoveOpen] = useState(false);
  const [removalOptions, setRemovalOptions] = useState<QueueRemovalOptions>(
    () => ({ ...defaultQueueRemovalOptions })
  );
  const {
    allSelected,
    allUnselected,
    anySelected,
    selectAll,
    unselectAll,
    useSelectedIds,
  } = useSelect<MovieQueueItem>();
  const selectedIds = useSelectedIds();
  const { removeMovieQueueItems, isRemovingMovieQueueItems } =
    useRemoveMovieQueueItems();

  const handleRefreshPress = useCallback(() => {
    queue.refetch();
  }, [queue]);

  const handleSelectAllChange = useCallback(
    ({ value }: CheckInputChanged) => {
      if (value) {
        selectAll();
      } else {
        unselectAll();
      }
    },
    [selectAll, unselectAll]
  );

  const handleRemoveSelectedPress = useCallback(() => {
    setIsConfirmRemoveOpen(true);
  }, []);

  const handleRemoveSelectedConfirm = useCallback(() => {
    removeMovieQueueItems({ ids: selectedIds, removalOptions });
    setIsConfirmRemoveOpen(false);
  }, [removeMovieQueueItems, removalOptions, selectedIds]);

  const handleRemoveSelectedClose = useCallback(() => {
    setIsConfirmRemoveOpen(false);
  }, []);

  const handleTableOptionChange = useCallback(
    (payload: TableOptionsChangePayload) => {
      if (payload.columns) {
        setColumns(payload.columns);
      }
    },
    []
  );

  return (
    <PageContent title={translate('Queue')}>
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarButton
            label={translate('Refresh')}
            iconName={icons.REFRESH}
            isSpinning={queue.isFetching}
            onPress={handleRefreshPress}
          />

          <PageToolbarSeparator />

          <PageToolbarButton
            label={translate('RemoveSelected')}
            iconName={icons.REMOVE}
            isDisabled={!anySelected}
            isSpinning={isRemovingMovieQueueItems}
            onPress={handleRemoveSelectedPress}
          />
        </PageToolbarSection>

        <PageToolbarSection alignContent={align.RIGHT}>
          <TableOptionsModalWrapper
            columns={columns}
            onTableOptionChange={handleTableOptionChange}
          >
            <PageToolbarButton
              label={translate('Options')}
              iconName={icons.TABLE}
            />
          </TableOptionsModalWrapper>
        </PageToolbarSection>
      </PageToolbar>

      <PageContentBody>
        {queue.isFetching && !queue.isFetched ? <LoadingIndicator /> : null}

        {!queue.isFetching && queue.error ? (
          <Alert kind={kinds.DANGER}>{translate('QueueLoadError')}</Alert>
        ) : null}

        {queue.isFetched && !queue.error && !queue.data.length ? (
          <Alert kind={kinds.INFO}>{translate('QueueIsEmpty')}</Alert>
        ) : null}

        {queue.isFetched && !queue.error && queue.data.length ? (
          <Table
            selectAll={true}
            allSelected={allSelected}
            allUnselected={allUnselected}
            columns={columns}
            onTableOptionChange={handleTableOptionChange}
            onSelectAllChange={handleSelectAllChange}
          >
            <TableBody>
              {queue.data.map((item) => (
                <MovieQueueRow key={item.id} item={item} columns={columns} />
              ))}
            </TableBody>
          </Table>
        ) : null}
      </PageContentBody>

      <QueueRemovalModal
        isOpen={isConfirmRemoveOpen}
        selectedCount={selectedIds.length}
        canChangeCategory={
          isConfirmRemoveOpen &&
          selectedIds.every((id) => {
            const item = queue.data.find((queueItem) => queueItem.id === id);

            return (
              !item?.isPending && !!item?.downloadClientHasPostImportCategory
            );
          })
        }
        canIgnore={
          isConfirmRemoveOpen &&
          selectedIds.every((id) => {
            const item = queue.data.find((queueItem) => queueItem.id === id);

            return !!item?.movieId && !item.isPending;
          })
        }
        isPending={
          isConfirmRemoveOpen &&
          selectedIds.some((id) =>
            queue.data.some((item) => item.id === id && item.isPending)
          )
        }
        removalOptions={removalOptions}
        onRemovalOptionsChange={setRemovalOptions}
        onRemovePress={handleRemoveSelectedConfirm}
        onModalClose={handleRemoveSelectedClose}
      />
    </PageContent>
  );
}

function MovieQueuePage() {
  const { data } = useMovieQueue();

  return (
    <SelectProvider<MovieQueueItem> items={data}>
      <MovieQueueContent />
    </SelectProvider>
  );
}

export default MovieQueuePage;
