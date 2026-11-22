import React, { useCallback, useMemo, useRef, useState } from 'react';
import Label from 'Components/Label';
import IconButton from 'Components/Link/IconButton';
import Link from 'Components/Link/Link';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableRow from 'Components/Table/TableRow';
import { icons, kinds } from 'Helpers/Props';
import {
  MovieRootFolder,
  useDeleteMovieRootFolder,
  useMovieRootFolders,
} from 'Movie/RootFolder/useMovieRootFolders';
import {
  arrangeRootFolders,
  moveRootFolder,
  readRootFolderDisplayOrder,
  saveRootFolderDisplayOrder,
} from 'RootFolder/rootFolderDisplayOrder';
import RootFolderDragHandle from 'RootFolder/RootFolderDragHandle';
import styles from 'RootFolder/RootFolderRow.css';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';

const columns: Column[] = [
  { name: 'path', label: () => translate('Path'), isVisible: true },
  { name: 'freeSpace', label: () => translate('FreeSpace'), isVisible: true },
  {
    name: 'unmappedFolders',
    label: () => translate('UnmappedFolders'),
    isVisible: true,
  },
  { name: 'actions', label: '', isVisible: true },
];

interface MovieImportRootFolderRowProps extends MovieRootFolder {
  onDragStartReorder: (id: number) => void;
  onPreviewReorder: (fromId: number, toId: number) => void;
  onCommitReorder: () => void;
  onDragEndReorder: () => void;
  onReorder: (fromId: number, toId: number) => void;
}

function MovieImportRootFolderRow(props: MovieImportRootFolderRowProps) {
  const {
    id,
    path,
    accessible,
    isEmpty,
    freeSpace = 0,
    unmappedFolders = [],
    onDragStartReorder,
    onPreviewReorder,
    onCommitReorder,
    onDragEndReorder,
    onReorder,
  } = props;
  const [isDeleteOpen, setIsDeleteOpen] = useState(false);
  const { deleteMovieRootFolder } = useDeleteMovieRootFolder(id);

  const onDeletePress = useCallback(() => {
    setIsDeleteOpen(true);
  }, []);

  const onDeleteClose = useCallback(() => {
    setIsDeleteOpen(false);
  }, []);

  const onDeleteConfirm = useCallback(() => {
    deleteMovieRootFolder();
    setIsDeleteOpen(false);
  }, [deleteMovieRootFolder]);

  return (
    <TableRow data-root-folder-id={id}>
      <TableRowCell>
        <div className={styles.pathContainer}>
          <RootFolderDragHandle
            id={id}
            onDragStartReorder={onDragStartReorder}
            onPreviewReorder={onPreviewReorder}
            onCommitReorder={onCommitReorder}
            onDragEndReorder={onDragEndReorder}
            onReorder={onReorder}
          />
          {accessible ? (
            <Link className={styles.link} to={`/movies/import/${id}`}>
              {path}
            </Link>
          ) : (
            path
          )}

          {accessible ? null : (
            <Label className={styles.label} kind={kinds.DANGER}>
              {translate('Unavailable')}
            </Label>
          )}

          {accessible && isEmpty ? (
            <Label className={styles.label} kind={kinds.WARNING}>
              {translate('Empty')}
            </Label>
          ) : null}
        </div>
      </TableRowCell>

      <TableRowCell className={styles.freeSpace}>
        {accessible && !isNaN(Number(freeSpace))
          ? formatBytes(freeSpace ?? 0)
          : '-'}
      </TableRowCell>

      <TableRowCell className={styles.unmappedFolders}>
        {accessible ? unmappedFolders.length : '-'}
      </TableRowCell>

      <TableRowCell className={styles.actions}>
        <IconButton
          title={translate('RemoveMovieRootFolder')}
          aria-label={translate('RemoveMovieRootFolder')}
          name={icons.REMOVE}
          onPress={onDeletePress}
        />
      </TableRowCell>

      <ConfirmModal
        isOpen={isDeleteOpen}
        kind={kinds.DANGER}
        title={translate('RemoveMovieRootFolder')}
        message={translate('RemoveMovieRootFolderMessageText', { path })}
        confirmLabel={translate('Remove')}
        onConfirm={onDeleteConfirm}
        onCancel={onDeleteClose}
      />
    </TableRow>
  );
}

function MovieImportRootFolders() {
  const { data } = useMovieRootFolders();
  const activeOrder = useRef<number[]>([]);
  const [displayOrder, setDisplayOrder] = useState(() =>
    readRootFolderDisplayOrder('movies')
  );
  const orderedRoots = useMemo(
    () => arrangeRootFolders(data, displayOrder),
    [data, displayOrder]
  );

  const handleDragStart = useCallback(
    (_id: number) => {
      activeOrder.current = orderedRoots.map((root) => root.id);
    },
    [orderedRoots]
  );

  const handleDragEnd = useCallback(() => {
    setDisplayOrder(readRootFolderDisplayOrder('movies'));
  }, []);
  const handleCommitReorder = useCallback(() => {
    if (activeOrder.current.length) {
      saveRootFolderDisplayOrder('movies', activeOrder.current);
      setDisplayOrder(activeOrder.current);
    }
  }, []);

  const handleReorder = useCallback(
    (fromId: number, toId: number) => {
      if (fromId === toId) {
        return;
      }

      const ids = moveRootFolder(
        orderedRoots.map((root) => root.id),
        fromId,
        toId
      );

      if (ids.length === 0) {
        return;
      }

      setDisplayOrder(ids);
      saveRootFolderDisplayOrder('movies', ids);
    },
    [orderedRoots]
  );

  const handlePreviewReorder = useCallback((fromId: number, toId: number) => {
    const next = moveRootFolder(activeOrder.current, fromId, toId);

    if (next.join(',') !== activeOrder.current.join(',')) {
      activeOrder.current = next;
      setDisplayOrder(next);
    }
  }, []);

  return (
    <Table columns={columns}>
      <TableBody>
        {orderedRoots.map((rootFolder) => (
          <MovieImportRootFolderRow
            key={rootFolder.id}
            {...rootFolder}
            onDragStartReorder={handleDragStart}
            onPreviewReorder={handlePreviewReorder}
            onCommitReorder={handleCommitReorder}
            onDragEndReorder={handleDragEnd}
            onReorder={handleReorder}
          />
        ))}
      </TableBody>
    </Table>
  );
}

export default MovieImportRootFolders;
