import React, {
  RefObject,
  useCallback,
  useEffect,
  useRef,
  useState,
} from 'react';
import { mapHorizontalScrollPosition } from './horizontalScrollSync';

/**
 * Always-reachable horizontal bar for import tables whose normal scrollbar
 * is below a long (or virtualized) list. It tracks the real table's scroll
 * offset in both directions, including mouse wheel/trackpad and keyboard.
 */
interface SyncedHorizontalScrollbarProps {
  targetRef: RefObject<HTMLDivElement>;
  resizeKey?: string;
}

interface ScrollGeometry {
  width: number;
  visible: boolean;
  atEnd: boolean;
}

function SyncedHorizontalScrollbar({
  targetRef,
  resizeKey,
}: SyncedHorizontalScrollbarProps) {
  const barRef = useRef<HTMLDivElement>(null);
  const [geometry, setGeometry] = useState<ScrollGeometry>({
    width: 0,
    visible: false,
    atEnd: true,
  });

  const handleHorizontalScroll = useCallback(
    (event: React.UIEvent<HTMLDivElement>) => {
      const target = targetRef.current;

      if (target) {
        const bar = event.currentTarget;
        const position = mapHorizontalScrollPosition(
          bar.scrollLeft,
          Math.max(0, bar.scrollWidth - bar.clientWidth),
          Math.max(0, target.scrollWidth - target.clientWidth)
        );

        if (Math.abs(target.scrollLeft - position) > 1) {
          target.scrollLeft = position;
        }
      }
    },
    [targetRef]
  );

  useEffect(() => {
    const target = targetRef.current;
    const bar = barRef.current;

    if (!target || !bar) {
      return;
    }

    const update = () => {
      const width = target.scrollWidth;
      const remaining = width - target.clientWidth;
      setGeometry((previous) => {
        const next = {
          width,
          visible: remaining > 2,
          atEnd: remaining - target.scrollLeft <= 2,
        };
        return previous.width === next.width &&
          previous.visible === next.visible &&
          previous.atEnd === next.atEnd
          ? previous
          : next;
      });
      const barMax = Math.max(0, bar.scrollWidth - bar.clientWidth);
      const position = mapHorizontalScrollPosition(
        target.scrollLeft,
        Math.max(0, remaining),
        barMax
      );

      if (Math.abs(bar.scrollLeft - position) > 1) {
        bar.scrollLeft = position;
      }
    };

    const observer = new ResizeObserver(update);
    observer.observe(target);

    // Column arrow adjustments change the table width without scrolling.
    if (target.firstElementChild) {
      observer.observe(target.firstElementChild);
    }

    target.addEventListener('scroll', update, { passive: true });
    window.addEventListener('resize', update);
    update();

    return () => {
      observer.disconnect();
      target.removeEventListener('scroll', update);
      window.removeEventListener('resize', update);
    };
  }, [targetRef, resizeKey]);

  return (
    <div
      role="group"
      aria-label="Library import horizontal columns"
      style={{
        display: geometry.visible ? 'block' : 'none',
        width: '100%',
        flex: '0 0 100%',
        minWidth: 0,
        paddingBottom: 10,
      }}
    >
      <div style={{ fontSize: 12, marginBottom: 3 }}>
        ↔ Scroll horizontally to view more columns
        {geometry.atEnd ? ' · End of columns' : ' →'}
      </div>
      <div
        ref={barRef}
        tabIndex={0}
        aria-label="Scroll import columns left or right"
        style={{
          width: '100%',
          maxWidth: '100%',
          overflowX: 'scroll',
          overflowY: 'hidden',
          height: 19,
          background: 'var(--pageFooterBackground)',
        }}
        onScroll={handleHorizontalScroll}
      >
        <div style={{ width: geometry.width, height: 1 }} />
      </div>
    </div>
  );
}

export default SyncedHorizontalScrollbar;
