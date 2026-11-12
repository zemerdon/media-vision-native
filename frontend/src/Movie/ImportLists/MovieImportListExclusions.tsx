import React, { useCallback, useEffect, useState } from 'react';
import { SelectProvider, useSelect } from 'App/Select/SelectContext';
import FieldSet from 'Components/FieldSet';
import IconButton from 'Components/Link/IconButton';
import SpinnerButton from 'Components/Link/SpinnerButton';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageSectionContent from 'Components/Page/PageSectionContent';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TablePager from 'Components/Table/TablePager';
import TableRow from 'Components/Table/TableRow';
import useModalOpenState from 'Helpers/Hooks/useModalOpenState';
import { icons, kinds } from 'Helpers/Props';
import { SortDirection } from 'Helpers/Props/sortDirections';
import styles from 'Settings/ImportLists/ImportListExclusions/ImportListExclusions.css';
import { CheckInputChanged } from 'typings/inputs';
import { TableOptionsChangePayload } from 'typings/Table';
import {
  registerPagePopulator,
  unregisterPagePopulator,
} from 'Utilities/pagePopulator';
import translate from 'Utilities/String/translate';
import EditMovieImportListExclusionModal from './EditMovieImportListExclusionModal';
import {
  setMovieImportListExclusionOption,
  setMovieImportListExclusionSort,
  useMovieImportListExclusionOptions,
} from './movieImportListExclusionOptionsStore';
import MovieImportListExclusionRow from './MovieImportListExclusionRow';
import useMovieImportListExclusions, {
  MovieImportListExclusion,
  useDeleteMovieImportListExclusions,
} from './useMovieImportListExclusions';

const COLUMNS: Column[] = [
  {
    name: 'title',
    label: () => translate('Title'),
    isVisible: true,
    isSortable: true,
  },
  {
    name: 'year',
    label: () => translate('Year'),
    isVisible: true,
    isSortable: true,
  },
  {
    name: 'imdbId',
    label: () => translate('ImdbId'),
    isVisible: true,
    isSortable: true,
  },
  {
    className: styles.actions,
    name: 'actions',
    label: '',
    isVisible: true,
    isSortable: false,
  },
];

function MovieImportListExclusionsContent() {
  const {
    records,
    totalPages,
    totalRecords,
    isFetching,
    isFetched,
    isLoading,
    error,
    page,
    goToPage,
    refetch,
  } = useMovieImportListExclusions();

  const { pageSize, sortKey, sortDirection } =
    useMovieImportListExclusionOptions();

  const { deleteMovieImportListExclusions, isDeleting } =
    useDeleteMovieImportListExclusions();

  const [isConfirmDeleteModalOpen, setIsConfirmDeleteModalOpen] =
    useState(false);

  const {
    allSelected,
    allUnselected,
    anySelected,
    getSelectedIds,
    selectAll,
    unselectAll,
  } = useSelect<MovieImportListExclusion>();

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

  const handleDeleteSelectedPress = useCallback(() => {
    setIsConfirmDeleteModalOpen(true);
  }, []);

  const handleDeleteSelectedConfirmed = useCallback(() => {
    deleteMovieImportListExclusions({ ids: getSelectedIds() });
    setIsConfirmDeleteModalOpen(false);
    unselectAll();
  }, [deleteMovieImportListExclusions, getSelectedIds, unselectAll]);

  const handleConfirmDeleteModalClose = useCallback(() => {
    setIsConfirmDeleteModalOpen(false);
  }, []);

  const handleSortPress = useCallback(
    (nextSortKey: string, nextSortDirection?: SortDirection) => {
      setMovieImportListExclusionSort({
        sortKey: nextSortKey,
        sortDirection: nextSortDirection,
      });
    },
    []
  );

  const handleTableOptionChange = useCallback(
    (payload: TableOptionsChangePayload) => {
      if (payload.pageSize) {
        setMovieImportListExclusionOption(
          'pageSize',
          payload.pageSize as number
        );
        goToPage(1);
      }
    },
    [goToPage]
  );

  const [isAddModalOpen, setAddModalOpen, setAddModalClosed] =
    useModalOpenState(false);

  const handleAddModalClose = useCallback(() => {
    setAddModalClosed();
    refetch();
  }, [refetch, setAddModalClosed]);

  useEffect(() => {
    const repopulate = () => {
      refetch();
    };

    registerPagePopulator(repopulate);

    return () => {
      unregisterPagePopulator(repopulate);
    };
  }, [refetch]);

  return (
    <FieldSet legend={translate('ImportListExclusions')}>
      <PageSectionContent
        errorMessage={translate('MovieImportListExclusionsLoadError')}
        isFetching={isLoading && !isFetched}
        isPopulated={isFetched}
        error={error}
      >
        <Table
          selectAll={true}
          allSelected={allSelected}
          allUnselected={allUnselected}
          columns={COLUMNS}
          canModifyColumns={false}
          pageSize={pageSize}
          sortKey={sortKey}
          sortDirection={sortDirection}
          onTableOptionChange={handleTableOptionChange}
          onSelectAllChange={handleSelectAllChange}
          onSortPress={handleSortPress}
        >
          <TableBody>
            {records.map((item) => (
              <MovieImportListExclusionRow
                key={item.id}
                {...item}
                onModalClose={refetch}
              />
            ))}

            <TableRow>
              <TableRowCell colSpan={4}>
                <SpinnerButton
                  kind={kinds.DANGER}
                  isSpinning={isDeleting}
                  isDisabled={!anySelected}
                  onPress={handleDeleteSelectedPress}
                >
                  {translate('Delete')}
                </SpinnerButton>
              </TableRowCell>

              <TableRowCell>
                <IconButton
                  name={icons.ADD}
                  aria-label={translate('Add')}
                  onPress={setAddModalOpen}
                />
              </TableRowCell>
            </TableRow>
          </TableBody>
        </Table>

        <TablePager
          page={page}
          totalPages={totalPages}
          totalRecords={totalRecords}
          isFetching={isFetching}
          onPageSelect={goToPage}
        />

        <EditMovieImportListExclusionModal
          isOpen={isAddModalOpen}
          onModalClose={handleAddModalClose}
        />

        <ConfirmModal
          isOpen={isConfirmDeleteModalOpen}
          kind={kinds.DANGER}
          title={translate('DeleteSelected')}
          message={translate(
            'DeleteSelectedMovieImportListExclusionsMessageText'
          )}
          confirmLabel={translate('DeleteSelected')}
          onConfirm={handleDeleteSelectedConfirmed}
          onCancel={handleConfirmDeleteModalClose}
        />
      </PageSectionContent>
    </FieldSet>
  );
}

function MovieImportListExclusions() {
  const { records } = useMovieImportListExclusions();

  return (
    <SelectProvider<MovieImportListExclusion> items={records}>
      <MovieImportListExclusionsContent />
    </SelectProvider>
  );
}

export default MovieImportListExclusions;
