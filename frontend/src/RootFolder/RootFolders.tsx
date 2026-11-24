import React, { useCallback, useMemo, useRef, useState } from 'react';
import Alert from 'Components/Alert';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import { kinds } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import {
  arrangeRootFolders,
  moveRootFolder,
  readRootFolderDisplayOrder,
  saveRootFolderDisplayOrder,
} from './rootFolderDisplayOrder';
import RootFolderRow from './RootFolderRow';
import useRootFolders from './useRootFolders';

const rootFolderColumns: Column[] = [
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
    name: 'unmappedFolders',
    label: () => translate('UnmappedFolders'),
    isVisible: true,
  },
  {
    name: 'actions',
    label: '',
    isVisible: true,
  },
];

function RootFolders() {
  const { isFetching, isFetched, error, data } = useRootFolders();
  const activeOrder = useRef<number[]>([]);
  const [displayOrder, setDisplayOrder] = useState(() =>
    readRootFolderDisplayOrder('series')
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
    setDisplayOrder(readRootFolderDisplayOrder('series'));
  }, []);
  const handleCommitReorder = useCallback(() => {
    if (activeOrder.current.length) {
      saveRootFolderDisplayOrder('series', activeOrder.current);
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
      saveRootFolderDisplayOrder('series', ids);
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

  if (isFetching && !isFetched) {
    return <LoadingIndicator />;
  }

  if (!isFetching && !!error) {
    return (
      <Alert kind={kinds.DANGER}>{translate('RootFoldersLoadError')}</Alert>
    );
  }

  return (
    <Table columns={rootFolderColumns}>
      <TableBody>
        {orderedRoots.map((rootFolder) => {
          return (
            <RootFolderRow
              key={rootFolder.id}
              id={rootFolder.id}
              path={rootFolder.path}
              accessible={rootFolder.accessible}
              isEmpty={rootFolder.isEmpty}
              freeSpace={rootFolder.freeSpace}
              unmappedFolders={rootFolder.unmappedFolders}
              onDragStartReorder={handleDragStart}
              onPreviewReorder={handlePreviewReorder}
              onCommitReorder={handleCommitReorder}
              onDragEndReorder={handleDragEnd}
              onReorder={handleReorder}
            />
          );
        })}
      </TableBody>
    </Table>
  );
}

export default RootFolders;
