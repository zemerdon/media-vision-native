import React, {
  KeyboardEvent,
  PointerEvent as ReactPointerEvent,
  useCallback,
  useEffect,
  useRef,
} from 'react';
import Icon from 'Components/Icon';
import { icons } from 'Helpers/Props';
import styles from './RootFolderDragHandle.css';

interface Props {
  id: number;
  onDragStartReorder: (id: number) => void;
  onDragEndReorder: () => void;
  onPreviewReorder?: (fromId: number, toId: number) => void;
  onCommitReorder?: () => void;
  onReorder: (fromId: number, toId: number) => void;
}

interface DragState {
  pointerId: number;
  startY: number;
  initialTop: number;
  translateY: number;
  row: HTMLTableRowElement;
}

function RootFolderDragHandle({
  id,
  onDragStartReorder,
  onDragEndReorder,
  onPreviewReorder,
  onCommitReorder,
  onReorder,
}: Props) {
  const drag = useRef<DragState | null>(null);
  const windowPointerUp = useRef<((event: PointerEvent) => void) | null>(null);
  const windowPointerCancel = useRef<((event: PointerEvent) => void) | null>(
    null
  );

  const detachPointerListeners = useCallback(() => {
    if (windowPointerUp.current) {
      window.removeEventListener('pointerup', windowPointerUp.current, true);
      windowPointerUp.current = null;
    }

    if (windowPointerCancel.current) {
      window.removeEventListener(
        'pointercancel',
        windowPointerCancel.current,
        true
      );
      windowPointerCancel.current = null;
    }
  }, []);

  const clearDraggedStyle = useCallback(() => {
    detachPointerListeners();
    const active = drag.current;

    if (!active) {
      return;
    }

    active.row.style.removeProperty('transform');
    active.row.removeAttribute('data-dragging-root');
    drag.current = null;
  }, [detachPointerListeners]);

  const finishPointer = useCallback(
    (pointerId: number, x: number, y: number) => {
      if (drag.current?.pointerId !== pointerId) {
        return;
      }

      if (!onCommitReorder) {
        const target = document
          .elementFromPoint(x, y)
          ?.closest<HTMLTableRowElement>('[data-root-folder-id]');
        const targetId = Number(target?.dataset.rootFolderId);

        if (Number.isSafeInteger(targetId) && targetId > 0 && targetId !== id) {
          onReorder(id, targetId);
        }
      }

      clearDraggedStyle();
      onCommitReorder?.();
    },
    [clearDraggedStyle, id, onCommitReorder, onReorder]
  );

  const cancelPointer = useCallback(
    (pointerId: number) => {
      if (drag.current?.pointerId !== pointerId) {
        return;
      }

      clearDraggedStyle();
      onDragEndReorder();
    },
    [clearDraggedStyle, onDragEndReorder]
  );

  // React may reinsert a keyed row during live reorder and revoke its
  // pointer capture. A window-capture listener still receives the
  // pointerup and commits the preview order on release.
  useEffect(
    () => () => {
      clearDraggedStyle();
    },
    [clearDraggedStyle]
  );

  const handlePointerDown = useCallback(
    (event: ReactPointerEvent<HTMLSpanElement>) => {
      if (!event.isPrimary || event.button !== 0) return;
      const row = event.currentTarget.closest<HTMLTableRowElement>(
        '[data-root-folder-id]'
      );
      if (!row) return;
      const startY = event.clientY;
      drag.current = {
        pointerId: event.pointerId,
        startY,
        initialTop: row.getBoundingClientRect().top,
        translateY: 0,
        row,
      };
      row.setAttribute('data-dragging-root', 'true');
      event.currentTarget.setPointerCapture(event.pointerId);
      onDragStartReorder(id);
      const onUp = (up: PointerEvent) =>
        finishPointer(up.pointerId, up.clientX, up.clientY);
      const onCancel = (cancel: PointerEvent) =>
        cancelPointer(cancel.pointerId);
      windowPointerUp.current = onUp;
      windowPointerCancel.current = onCancel;
      window.addEventListener('pointerup', onUp, true);
      window.addEventListener('pointercancel', onCancel, true);
      event.preventDefault();
    },
    [cancelPointer, finishPointer, id, onDragStartReorder]
  );

  const handlePointerMove = useCallback(
    (event: ReactPointerEvent<HTMLSpanElement>) => {
      const moving = drag.current;
      if (!moving || event.pointerId !== moving.pointerId) return;

      // Compensate for the table row's movement as the siblings reorder.
      // This keeps the dragged row following the pointer on the Y axis only.
      const layoutTop =
        moving.row.getBoundingClientRect().top - moving.translateY;
      moving.translateY =
        moving.initialTop + event.clientY - moving.startY - layoutTop;
      moving.row.style.transform = `translate3d(0,${moving.translateY}px,0)`;

      const rows = Array.from(
        moving.row.parentElement?.querySelectorAll<HTMLTableRowElement>(
          '[data-root-folder-id]'
        ) ?? []
      );
      const target = rows.find((row) => {
        if (row === moving.row) return false;
        const bounds = row.getBoundingClientRect();
        return event.clientY >= bounds.top && event.clientY <= bounds.bottom;
      });
      const targetId = Number(target?.dataset.rootFolderId);

      if (Number.isSafeInteger(targetId) && targetId > 0) {
        onPreviewReorder?.(id, targetId);
      }
    },
    [id, onPreviewReorder]
  );

  const handlePointerUp = useCallback(
    (event: ReactPointerEvent<HTMLSpanElement>) =>
      finishPointer(event.pointerId, event.clientX, event.clientY),
    [finishPointer]
  );

  const handlePointerCancel = useCallback(
    (event: ReactPointerEvent<HTMLSpanElement>) =>
      cancelPointer(event.pointerId),
    [cancelPointer]
  );

  const handleKeyDown = useCallback(
    (event: KeyboardEvent<HTMLSpanElement>) => {
      if (event.key !== 'ArrowUp' && event.key !== 'ArrowDown') return;
      event.preventDefault();
      const row = event.currentTarget.closest<HTMLTableRowElement>(
        '[data-root-folder-id]'
      );
      const rows = Array.from(
        row?.parentElement?.querySelectorAll<HTMLTableRowElement>(
          '[data-root-folder-id]'
        ) ?? []
      );
      const index = row ? rows.indexOf(row) : -1;
      const target = rows[index + (event.key === 'ArrowUp' ? -1 : 1)];
      const targetId = Number(target?.dataset.rootFolderId);

      if (index >= 0 && Number.isSafeInteger(targetId) && targetId > 0) {
        onReorder(id, targetId);
      }
    },
    [id, onReorder]
  );

  return (
    <span
      className={styles.handle}
      role="button"
      tabIndex={0}
      aria-label="Reorder root folder; move vertically or use arrow keys"
      title="Drag up or down to reorder. Arrow keys also work."
      onPointerDown={handlePointerDown}
      onPointerMove={handlePointerMove}
      onPointerUp={handlePointerUp}
      onPointerCancel={handlePointerCancel}
      onKeyDown={handleKeyDown}
    >
      <Icon name={icons.REORDER} />
    </span>
  );
}

export default RootFolderDragHandle;
