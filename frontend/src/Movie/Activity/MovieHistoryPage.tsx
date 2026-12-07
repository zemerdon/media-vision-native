/* eslint-disable react/jsx-no-bind -- Existing history actions use event-bound callbacks. */
import React, { useCallback, useMemo, useState } from 'react';
import Alert from 'Components/Alert';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableOptionsModalWrapper from 'Components/Table/TableOptions/TableOptionsModalWrapper';
import TableRow from 'Components/Table/TableRow';
import { align, icons, kinds } from 'Helpers/Props';
import { SortDirection } from 'Helpers/Props/sortDirections';
import MovieHistoryMarkAsFailedButton from 'Movie/History/MovieHistoryMarkAsFailedButton';
import { TableOptionsChangePayload } from 'typings/Table';
import {
  historySizeBytes,
  historySizeLabel,
} from 'Utilities/Number/historySize';
import translate from 'Utilities/String/translate';
import { useClearMovieHistory, useMovieHistory } from './useMovieActivity';

const defaultColumns: Column[] = [
  {
    name: 'date',
    label: () => translate('Date'),
    isVisible: true,
    isSortable: true,
  },
  { name: 'eventType', label: () => translate('EventType'), isVisible: true },
  {
    name: 'sourceTitle',
    label: () => translate('SourceTitle'),
    isVisible: true,
  },
  {
    name: 'downloadClient',
    label: () => translate('DownloadClient'),
    isVisible: true,
  },
  { name: 'message', label: () => translate('Message'), isVisible: true },
  { name: 'size', label: 'Size', isVisible: true, isSortable: true },
  { name: 'actions', label: '', isVisible: true, isModifiable: 'disabled' },
];

function MovieHistoryPage() {
  const history = useMovieHistory();
  const [columns, setColumns] = useState(defaultColumns);
  const [sortKey, setSortKey] = useState('date');
  const [sortDirection, setSortDirection] =
    useState<SortDirection>('descending');
  // The Movies history endpoint returns the full Movies-owned collection,
  // so this sorts every returned row, not just one visible page.
  const sortedHistory = useMemo(() => {
    const direction = sortDirection === 'ascending' ? 1 : -1;

    return [...history.data].sort((left, right) => {
      if (sortKey === 'size') {
        const a = historySizeBytes(left.data);
        const b = historySizeBytes(right.data);

        // Unknown historic sizes belong at the bottom in either direction.
        if (a === null) return b === null ? 0 : 1;
        if (b === null) return -1;

        const comparison = Math.sign(a - b);
        return comparison === 0
          ? new Date(right.date).getTime() - new Date(left.date).getTime()
          : comparison * direction;
      }

      const a = new Date(left.date).getTime();
      const b = new Date(right.date).getTime();
      return (a - b) * direction;
    });
  }, [history.data, sortKey, sortDirection]);

  const handleSortPress = useCallback(
    (key: string, requestedDirection?: SortDirection) => {
      setSortDirection(
        (direction) =>
          requestedDirection ??
          (key !== sortKey || direction === 'descending'
            ? 'ascending'
            : 'descending')
      );
      setSortKey(key);
    },
    [sortKey]
  );
  const [clearOpen, setClearOpen] = useState(false);
  const { clearHistory, isClearingHistory, clearHistoryError } =
    useClearMovieHistory();
  const confirmClearHistory = useCallback(() => {
    clearHistory(undefined, { onSuccess: () => setClearOpen(false) });
  }, [clearHistory]);

  const handleRefreshPress = useCallback(() => {
    history.refetch();
  }, [history]);

  const handleTableOptionChange = useCallback(
    (payload: TableOptionsChangePayload) => {
      if (payload.columns) {
        setColumns(payload.columns);
      }
    },
    []
  );

  return (
    <PageContent title={translate('History')}>
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarButton
            label={translate('Refresh')}
            iconName={icons.REFRESH}
            isSpinning={history.isFetching}
            onPress={handleRefreshPress}
          />
          <PageToolbarButton
            label="Clear History"
            iconName={icons.CLEAR}
            isDisabled={!history.data.length || isClearingHistory}
            onPress={() => setClearOpen(true)}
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
        {clearHistoryError ? (
          <Alert kind={kinds.DANGER}>
            Could not clear Movie history. Nothing else was changed.
          </Alert>
        ) : null}
        {history.isFetching && !history.isFetched ? <LoadingIndicator /> : null}

        {!history.isFetching && history.error ? (
          <Alert kind={kinds.DANGER}>{translate('HistoryLoadError')}</Alert>
        ) : null}

        {history.isFetched && !history.error && !history.data.length ? (
          <Alert kind={kinds.INFO}>{translate('NoHistoryFound')}</Alert>
        ) : null}

        {history.isFetched && !history.error && history.data.length ? (
          <Table
            columns={columns}
            sortKey={sortKey}
            sortDirection={sortDirection}
            onSortPress={handleSortPress}
            onTableOptionChange={handleTableOptionChange}
          >
            <TableBody>
              {sortedHistory.map((item) => (
                <TableRow key={item.id}>
                  {columns.map((column) => {
                    if (!column.isVisible) {
                      return null;
                    }

                    if (column.name === 'date') {
                      return (
                        <TableRowCell key={column.name}>
                          {new Date(item.date).toLocaleString()}
                        </TableRowCell>
                      );
                    }

                    if (column.name === 'eventType') {
                      return (
                        <TableRowCell key={column.name}>
                          {item.eventType}
                        </TableRowCell>
                      );
                    }

                    if (column.name === 'sourceTitle') {
                      return (
                        <TableRowCell key={column.name}>
                          {item.sourceTitle}
                        </TableRowCell>
                      );
                    }

                    if (column.name === 'downloadClient') {
                      return (
                        <TableRowCell key={column.name}>
                          {item.data?.downloadClientName ||
                            item.data?.downloadClient ||
                            '-'}
                        </TableRowCell>
                      );
                    }

                    if (column.name === 'size') {
                      return (
                        <TableRowCell
                          key={column.name}
                          style={{ textAlign: 'right', whiteSpace: 'nowrap' }}
                        >
                          {historySizeLabel(item.data)}
                        </TableRowCell>
                      );
                    }

                    if (column.name === 'message') {
                      return (
                        <TableRowCell key={column.name}>
                          {item.data?.message || '-'}
                        </TableRowCell>
                      );
                    }

                    if (column.name === 'actions') {
                      return (
                        <TableRowCell key={column.name}>
                          {item.eventType === 'downloadGrabbed' ? (
                            <MovieHistoryMarkAsFailedButton
                              id={item.id}
                              sourceTitle={item.sourceTitle}
                            />
                          ) : null}
                        </TableRowCell>
                      );
                    }

                    return null;
                  })}
                </TableRow>
              ))}
            </TableBody>
          </Table>
        ) : null}
      </PageContentBody>
      <ConfirmModal
        isOpen={clearOpen}
        kind={kinds.DANGER}
        title="Clear Movie History"
        message="Permanently remove Movies history records? This does not remove files, downloads, Series history, or blocklisted releases."
        confirmLabel="Clear History"
        isSpinning={isClearingHistory}
        onConfirm={confirmClearHistory}
        onCancel={() => setClearOpen(false)}
      />
    </PageContent>
  );
}

export default MovieHistoryPage;
