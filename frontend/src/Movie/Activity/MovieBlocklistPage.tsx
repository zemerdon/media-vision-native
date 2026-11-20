import React, { useCallback, useState } from 'react';
import { SelectProvider, useSelect } from 'App/Select/SelectContext';
import Alert from 'Components/Alert';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableOptionsModalWrapper from 'Components/Table/TableOptions/TableOptionsModalWrapper';
import { align, icons, kinds } from 'Helpers/Props';
import { CheckInputChanged } from 'typings/inputs';
import { TableOptionsChangePayload } from 'typings/Table';
import translate from 'Utilities/String/translate';
import { MovieBlocklistItem } from './MovieActivity';
import MovieBlocklistRow from './MovieBlocklistRow';
import {
  useDeleteMovieBlocklistItems,
  useMovieBlocklist,
} from './useMovieActivity';

const defaultColumns: Column[] = [
  { name: 'movie', label: () => translate('Movie'), isVisible: true },
  { name: 'date', label: () => translate('Date'), isVisible: true },
  {
    name: 'sourceTitle',
    label: () => translate('SourceTitle'),
    isVisible: true,
  },
  { name: 'indexer', label: () => translate('Indexer'), isVisible: true },
  { name: 'message', label: () => translate('Message'), isVisible: true },
  { name: 'actions', label: '', isVisible: true, isModifiable: 'disabled' },
];

function MovieBlocklistContent() {
  const blocklist = useMovieBlocklist();
  const [columns, setColumns] = useState(defaultColumns);
  const [confirmMode, setConfirmMode] = useState<'selected' | 'all' | null>(
    null
  );
  const {
    allSelected,
    allUnselected,
    anySelected,
    selectAll,
    unselectAll,
    useSelectedIds,
  } = useSelect<MovieBlocklistItem>();
  const selectedIds = useSelectedIds();
  const { deleteMovieBlocklistItems, isDeletingMovieBlocklistItems } =
    useDeleteMovieBlocklistItems();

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
    setConfirmMode('selected');
  }, []);

  const handleClearPress = useCallback(() => {
    setConfirmMode('all');
  }, []);

  const handleConfirm = useCallback(() => {
    const ids =
      confirmMode === 'all'
        ? blocklist.data.map((item) => item.id)
        : selectedIds;

    deleteMovieBlocklistItems({ ids });
    setConfirmMode(null);
  }, [blocklist.data, confirmMode, deleteMovieBlocklistItems, selectedIds]);

  const handleConfirmClose = useCallback(() => {
    setConfirmMode(null);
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
    <PageContent title={translate('Blocklist')}>
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarButton
            label={translate('RemoveSelected')}
            iconName={icons.REMOVE}
            isDisabled={!anySelected}
            isSpinning={isDeletingMovieBlocklistItems}
            onPress={handleRemoveSelectedPress}
          />

          <PageToolbarButton
            label={translate('Clear')}
            iconName={icons.CLEAR}
            isDisabled={!blocklist.data.length}
            isSpinning={isDeletingMovieBlocklistItems}
            onPress={handleClearPress}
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
        {blocklist.isFetching && !blocklist.isFetched ? (
          <LoadingIndicator />
        ) : null}

        {!blocklist.isFetching && blocklist.error ? (
          <Alert kind={kinds.DANGER}>{translate('BlocklistLoadError')}</Alert>
        ) : null}

        {blocklist.isFetched && !blocklist.error && !blocklist.data.length ? (
          <Alert kind={kinds.INFO}>{translate('NoBlocklistItems')}</Alert>
        ) : null}

        {blocklist.isFetched && !blocklist.error && blocklist.data.length ? (
          <Table
            selectAll={true}
            allSelected={allSelected}
            allUnselected={allUnselected}
            columns={columns}
            onTableOptionChange={handleTableOptionChange}
            onSelectAllChange={handleSelectAllChange}
          >
            <TableBody>
              {blocklist.data.map((item) => (
                <MovieBlocklistRow
                  key={item.id}
                  item={item}
                  columns={columns}
                />
              ))}
            </TableBody>
          </Table>
        ) : null}
      </PageContentBody>

      <ConfirmModal
        isOpen={confirmMode != null}
        kind={kinds.DANGER}
        title={
          confirmMode === 'all'
            ? translate('ClearBlocklist')
            : translate('RemoveSelected')
        }
        message={
          confirmMode === 'all'
            ? translate('ClearBlocklistMessageText')
            : translate('RemoveSelectedBlocklistMessageText')
        }
        confirmLabel={
          confirmMode === 'all'
            ? translate('Clear')
            : translate('RemoveSelected')
        }
        onConfirm={handleConfirm}
        onCancel={handleConfirmClose}
      />
    </PageContent>
  );
}

function MovieBlocklistPage() {
  const { data } = useMovieBlocklist();

  return (
    <SelectProvider<MovieBlocklistItem> items={data}>
      <MovieBlocklistContent />
    </SelectProvider>
  );
}

export default MovieBlocklistPage;
