import React, { useCallback, useMemo, useRef, useState } from 'react';
import Alert from 'Components/Alert';
import Label from 'Components/Label';
import IconButton from 'Components/Link/IconButton';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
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
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';

const columns: Column[] = [
  {
    name: 'path',
    label: () => translate('Path'),
    isVisible: true,
  },
  {
    name: 'freeSpace',
    label: () => translate('FreeSpace'),
    isVisible: true,
  },
  {
    name: 'actions',
    label: '',
    isVisible: true,
  },
];

function MovieRootFolderRow({
  id,
  path,
  accessible,
  isEmpty,
  freeSpace,
  onDragStartReorder,
  onPreviewReorder,
  onCommitReorder,
  onDragEndReorder,
  onReorder,
}: MovieRootFolder & {
  onDragStartReorder: (id: number) => void;
  onPreviewReorder: (fromId: number, toId: number) => void;
  onCommitReorder: () => void;
  onDragEndReorder: () => void;
  onReorder: (fromId: number, toId: number) => void;
}) {
  const [isDeleteModalOpen, setIsDeleteModalOpen] = useState(false);
  const { deleteMovieRootFolder, isDeleting, deleteError } =
    useDeleteMovieRootFolder(id);

  const handleDeletePress = useCallback(() => {
    setIsDeleteModalOpen(true);
  }, []);

  const handleDeleteCancel = useCallback(() => {
    setIsDeleteModalOpen(false);
  }, []);

  const handleDeleteConfirm = useCallback(() => {
    deleteMovieRootFolder(undefined, {
      onSuccess: () => setIsDeleteModalOpen(false),
    });
  }, [deleteMovieRootFolder]);

  return (
    <>
      <TableRow data-root-folder-id={id}>
        <TableRowCell>
          <RootFolderDragHandle
            id={id}
            onDragStartReorder={onDragStartReorder}
            onPreviewReorder={onPreviewReorder}
            onCommitReorder={onCommitReorder}
            onDragEndReorder={onDragEndReorder}
            onReorder={onReorder}
          />
          {path}

          {accessible ? null : (
            <Label kind={kinds.DANGER}>{translate('Unavailable')}</Label>
          )}

          {accessible && isEmpty ? (
            <Label kind={kinds.WARNING}>{translate('Empty')}</Label>
          ) : null}
        </TableRowCell>

        <TableRowCell>
          {accessible && freeSpace != null ? formatBytes(freeSpace) : '-'}
        </TableRowCell>

        <TableRowCell>
          <IconButton
            title={translate('RemoveMovieRootFolder')}
            aria-label={translate('RemoveMovieRootFolder')}
            name={icons.REMOVE}
            isDisabled={isDeleting}
            onPress={handleDeletePress}
          />
        </TableRowCell>
      </TableRow>

      <ConfirmModal
        isOpen={isDeleteModalOpen}
        kind={kinds.DANGER}
        title={translate('RemoveMovieRootFolder')}
        message={
          deleteError
            ? translate('MovieRootFolderDeleteBlocked')
            : translate('RemoveMovieRootFolderMessageText', { path })
        }
        confirmLabel={translate('Remove')}
        onConfirm={handleDeleteConfirm}
        onCancel={handleDeleteCancel}
      />
    </>
  );
}

function MovieRootFolders() {
  const { isFetching, isFetched, error, data } = useMovieRootFolders();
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
    (fromId: number, targetId: number) => {
      if (fromId === targetId) return;
      const ids = moveRootFolder(
        orderedRoots.map((root) => root.id),
        fromId,
        targetId
      );
      setDisplayOrder(ids);
      saveRootFolderDisplayOrder('movies', ids);
    },
    [orderedRoots]
  );

  const handlePreviewReorder = useCallback(
    (fromId: number, targetId: number) => {
      const next = moveRootFolder(activeOrder.current, fromId, targetId);

      if (next.join(',') !== activeOrder.current.join(',')) {
        activeOrder.current = next;
        setDisplayOrder(next);
      }
    },
    []
  );

  if (isFetching && !isFetched) {
    return <LoadingIndicator />;
  }

  if (!isFetching && error) {
    return (
      <Alert kind={kinds.DANGER}>
        {translate('MovieRootFoldersLoadError')}
      </Alert>
    );
  }

  return (
    <Table columns={columns}>
      <TableBody>
        {orderedRoots.map((rootFolder) => (
          <MovieRootFolderRow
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

export default MovieRootFolders;
