import React, { useCallback, useState } from 'react';
import { SelectProvider, useSelect } from 'App/Select/SelectContext';
import Alert from 'Components/Alert';
import Button from 'Components/Link/Button';
import SpinnerButton from 'Components/Link/SpinnerButton';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableSelectCell from 'Components/Table/Cells/TableSelectCell';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableRow from 'Components/Table/TableRow';
import { kinds } from 'Helpers/Props';
import { useMovieQualityProfiles } from 'Movie/Quality/useMovieQualityProfiles';
import { useMovieRootFolders } from 'Movie/RootFolder/useMovieRootFolders';
import MovieTagApiProvider from 'Movie/Tags/MovieTagApiProvider';
import styles from 'Settings/ImportLists/ImportLists/Manage/ManageImportListsModalContent.css';
import TagsModal from 'Settings/ImportLists/ImportLists/Manage/Tags/TagsModal';
import { CheckInputChanged } from 'typings/inputs';
import { SelectStateInputProps } from 'typings/props';
import translate from 'Utilities/String/translate';
import ManageMovieImportListsEditModal from './ManageMovieImportListsEditModal';
import {
  MovieImportListModel,
  useBulkDeleteMovieImportLists,
  useBulkEditMovieImportLists,
  useMovieImportListsData,
  useSortedMovieImportLists,
} from './useMovieImportLists';

const COLUMNS: Column[] = [
  { name: 'name', label: () => translate('Name'), isVisible: true },
  {
    name: 'implementation',
    label: () => translate('Implementation'),
    isVisible: true,
  },
  {
    name: 'qualityProfileId',
    label: () => translate('QualityProfile'),
    isVisible: true,
  },
  {
    name: 'rootFolderId',
    label: () => translate('RootFolder'),
    isVisible: true,
  },
  {
    name: 'enabled',
    label: () => translate('Enabled'),
    isVisible: true,
  },
  {
    name: 'enableAutomaticAdd',
    label: () => translate('AutoAdd'),
    isVisible: true,
  },
  { name: 'tags', label: () => translate('Tags'), isVisible: true },
];

function Row({
  item,
  columns,
}: {
  item: MovieImportListModel;
  columns: Column[];
}) {
  const { toggleSelected, useIsSelected } = useSelect<MovieImportListModel>();
  const isSelected = useIsSelected(item.id);
  const { data: profiles } = useMovieQualityProfiles();
  const { data: roots } = useMovieRootFolders();

  const handleSelected = useCallback(
    ({ id, value, shiftKey = false }: SelectStateInputProps) => {
      toggleSelected({ id, isSelected: value, shiftKey });
    },
    [toggleSelected]
  );

  return (
    <TableRow>
      <TableSelectCell
        id={item.id}
        isSelected={isSelected}
        onSelectedChange={handleSelected}
      />

      {columns.map((column) => {
        if (!column.isVisible) {
          return null;
        }

        if (column.name === 'name') {
          return <TableRowCell key={column.name}>{item.name}</TableRowCell>;
        }

        if (column.name === 'implementation') {
          return (
            <TableRowCell key={column.name}>
              {item.implementationName}
            </TableRowCell>
          );
        }

        if (column.name === 'qualityProfileId') {
          return (
            <TableRowCell key={column.name}>
              {profiles.find((p) => p.id === item.qualityProfileId)?.name ??
                '-'}
            </TableRowCell>
          );
        }

        if (column.name === 'rootFolderId') {
          return (
            <TableRowCell key={column.name}>
              {roots.find((r) => r.id === item.rootFolderId)?.path ?? '-'}
            </TableRowCell>
          );
        }

        if (column.name === 'enabled') {
          return (
            <TableRowCell key={column.name}>
              {item.enabled ? translate('Enabled') : translate('Disabled')}
            </TableRowCell>
          );
        }

        if (column.name === 'enableAutomaticAdd') {
          return (
            <TableRowCell key={column.name}>
              {item.enableAutomaticAdd
                ? translate('Enabled')
                : translate('Disabled')}
            </TableRowCell>
          );
        }

        if (column.name === 'tags') {
          return (
            <TableRowCell key={column.name}>
              {(item.tags ?? []).length}
            </TableRowCell>
          );
        }

        return null;
      })}
    </TableRow>
  );
}

interface InnerProps {
  onModalClose: () => void;
}

function Inner({ onModalClose }: InnerProps) {
  const { data, isFetching, isFetched, error } = useSortedMovieImportLists();
  const {
    allSelected,
    allUnselected,
    anySelected,
    selectAll,
    unselectAll,
    useSelectedIds,
  } = useSelect<MovieImportListModel>();
  const ids = useSelectedIds();
  const [isEditOpen, setIsEditOpen] = useState(false);
  const [isTagsOpen, setIsTagsOpen] = useState(false);
  const [isDeleteOpen, setIsDeleteOpen] = useState(false);

  const { bulkEditMovieImportLists, isSavingMovieImportLists } =
    useBulkEditMovieImportLists(() => {
      setIsEditOpen(false);
      setIsTagsOpen(false);
    });
  const { bulkDeleteMovieImportLists, isDeletingMovieImportLists } =
    useBulkDeleteMovieImportLists(() => setIsDeleteOpen(false));

  const handleSelectAll = useCallback(
    ({ value }: CheckInputChanged) => {
      if (value) {
        selectAll();
      } else {
        unselectAll();
      }
    },
    [selectAll, unselectAll]
  );

  const handleEditSave = useCallback(
    (payload: Record<string, unknown>) => {
      bulkEditMovieImportLists({ ids, ...payload });
    },
    [bulkEditMovieImportLists, ids]
  );

  const handleTagsApply = useCallback(
    (tags: number[], applyTags: string) => {
      bulkEditMovieImportLists({ ids, tags, applyTags });
    },
    [bulkEditMovieImportLists, ids]
  );

  const handleDelete = useCallback(() => {
    bulkDeleteMovieImportLists({ ids });
  }, [bulkDeleteMovieImportLists, ids]);

  const handleOpenDelete = useCallback(() => {
    setIsDeleteOpen(true);
  }, []);

  const handleOpenEdit = useCallback(() => {
    setIsEditOpen(true);
  }, []);

  const handleOpenTags = useCallback(() => {
    setIsTagsOpen(true);
  }, []);

  const handleCloseEdit = useCallback(() => {
    setIsEditOpen(false);
  }, []);

  const handleCloseTags = useCallback(() => {
    setIsTagsOpen(false);
  }, []);

  const handleCloseDelete = useCallback(() => {
    setIsDeleteOpen(false);
  }, []);

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>{translate('ManageImportLists')}</ModalHeader>
      <ModalBody>
        {isFetching ? <LoadingIndicator /> : null}
        {error ? (
          <Alert kind={kinds.DANGER}>{translate('ImportListsLoadError')}</Alert>
        ) : null}
        {isFetched && !error && !data.length ? (
          <Alert kind={kinds.INFO}>{translate('NoImportListsFound')}</Alert>
        ) : null}
        {isFetched && !error && data.length ? (
          <Table
            columns={COLUMNS}
            horizontalScroll={true}
            selectAll={true}
            allSelected={allSelected}
            allUnselected={allUnselected}
            onSelectAllChange={handleSelectAll}
          >
            <TableBody>
              {data.map((item) => (
                <Row key={item.id} item={item} columns={COLUMNS} />
              ))}
            </TableBody>
          </Table>
        ) : null}
      </ModalBody>

      <ModalFooter>
        <div className={styles.leftButtons}>
          <SpinnerButton
            kind={kinds.DANGER}
            isSpinning={isDeletingMovieImportLists}
            isDisabled={!anySelected}
            onPress={handleOpenDelete}
          >
            {translate('Delete')}
          </SpinnerButton>
          <SpinnerButton
            isSpinning={isSavingMovieImportLists}
            isDisabled={!anySelected}
            onPress={handleOpenEdit}
          >
            {translate('Edit')}
          </SpinnerButton>
          <SpinnerButton
            isSpinning={isSavingMovieImportLists}
            isDisabled={!anySelected}
            onPress={handleOpenTags}
          >
            {translate('SetTags')}
          </SpinnerButton>
        </div>

        <Button onPress={onModalClose}>{translate('Close')}</Button>
      </ModalFooter>

      <ManageMovieImportListsEditModal
        isOpen={isEditOpen}
        onSave={handleEditSave}
        onModalClose={handleCloseEdit}
      />

      <TagsModal
        isOpen={isTagsOpen}
        ids={ids}
        onApplyTagsPress={handleTagsApply}
        onModalClose={handleCloseTags}
      />

      <ConfirmModal
        isOpen={isDeleteOpen}
        kind={kinds.DANGER}
        title={translate('DeleteSelectedImportLists')}
        message={translate('DeleteSelectedImportListsMessageText', {
          count: ids.length,
        })}
        confirmLabel={translate('Delete')}
        onConfirm={handleDelete}
        onCancel={handleCloseDelete}
      />
    </ModalContent>
  );
}

function ManageMovieImportListsModalContent(props: InnerProps) {
  const items = useMovieImportListsData();

  return (
    <MovieTagApiProvider>
      <SelectProvider<MovieImportListModel> items={items}>
        <Inner {...props} />
      </SelectProvider>
    </MovieTagApiProvider>
  );
}

export default ManageMovieImportListsModalContent;
