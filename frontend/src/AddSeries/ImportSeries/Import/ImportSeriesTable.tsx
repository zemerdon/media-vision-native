import React, {
  RefObject,
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import { FixedSizeList, ListChildComponentProps } from 'react-window';
import { useAppDimension } from 'App/appStore';
import { useSelect } from 'App/Select/SelectContext';
import { fitLibraryImportColumns } from 'Components/Table/fitLibraryImportColumns';
import VirtualTable from 'Components/Table/VirtualTable';
import useMeasure from 'Helpers/Hooks/useMeasure';
import { CheckInputChanged } from 'typings/inputs';
import ImportSeriesHeader from './ImportSeriesHeader';
import ImportSeriesRow from './ImportSeriesRow';
import {
  UnamppedFolderItem,
  useEnsureImportSeriesItems,
} from './importSeriesStore';
import styles from './ImportSeriesTable.css';

// Do not change the 52px row height. Widths only.
const ROW_HEIGHT = 52;
const WIDTH_KEY = 'mv-series-import-column-widths-v2';
const LEGACY_WIDTH_KEY = 'mv-series-import-column-widths-v1';
const LEGACY_DEFAULT_WIDTHS: Record<string, number> = {
  folder: 330,
  search: 220,
  match: 540,
  monitor: 195,
  qualityProfileId: 230,
  seriesType: 155,
  seasonFolder: 155,
};
const DEFAULT_WIDTHS: Record<string, number> = {
  folder: 240,
  search: 155,
  match: 280,
  monitor: 120,
  qualityProfileId: 166,
  seriesType: 130,
  seasonFolder: 140,
};
const SELECT_WIDTH = 36;

function readColumnWidths(): Record<string, number> {
  try {
    const current = localStorage.getItem(WIDTH_KEY);
    const saved = JSON.parse(
      current ?? localStorage.getItem(LEGACY_WIDTH_KEY) ?? '{}'
    );
    const result = { ...DEFAULT_WIDTHS };
    Object.keys(result).forEach((name) => {
      if (
        Number.isFinite(saved?.[name]) &&
        saved[name] >= 80 &&
        saved[name] <= 2500 &&
        (current !== null || saved[name] !== LEGACY_DEFAULT_WIDTHS[name])
      ) {
        result[name] = saved[name];
      }
    });
    return result;
  } catch {
    return { ...DEFAULT_WIDTHS };
  }
}

interface RowItemData {
  items: UnamppedFolderItem[];
}

interface ImportSeriesTableProps {
  items: UnamppedFolderItem[];
  scrollerRef: RefObject<HTMLElement>;
  horizontalScrollerRef: RefObject<HTMLDivElement>;
}

function Row({ index, style, data }: ListChildComponentProps<RowItemData>) {
  const { items } = data;

  if (index >= items.length) {
    return null;
  }

  const item = items[index];

  return (
    <div
      style={{
        display: 'flex',
        justifyContent: 'flex-start',
        ...style,
      }}
      className={styles.row}
    >
      <ImportSeriesRow key={item.id} unmappedFolder={item} />
    </div>
  );
}

function ImportSeriesTable({
  items,
  scrollerRef,
  horizontalScrollerRef,
}: ImportSeriesTableProps) {
  const isSmallScreen = useAppDimension('isSmallScreen');
  const { allSelected, allUnselected, selectAll, unselectAll, useHasItems } =
    useSelect();

  const listRef = useRef<FixedSizeList<RowItemData>>(null);
  const [widthRef, bounds] = useMeasure();
  const [columnWidths, setColumnWidths] = useState(readColumnWidths);
  const fittedWidths = useMemo(
    () =>
      fitLibraryImportColumns(
        { select: SELECT_WIDTH, ...columnWidths },
        bounds.width
      ),
    [bounds.width, columnWidths]
  );

  useEffect(() => {
    try {
      localStorage.setItem(WIDTH_KEY, JSON.stringify(columnWidths));
    } catch {
      // Browser storage may be disabled.
    }
  }, [columnWidths]);

  const commitColumnResize = useCallback(
    (name: string, width: number) => {
      setColumnWidths((previous) => ({
        ...previous,
        [name]: Math.min(
          2500,
          Math.max(
            80,
            previous[name] + width - (fittedWidths[name] ?? previous[name])
          )
        ),
      }));
    },
    [fittedWidths]
  );

  const sizingStyle = useMemo(() => {
    const styles: Record<string, string> = {};
    Object.entries(fittedWidths).forEach(([name, width]) => {
      styles[`--mv-series-${name}-width`] = `${width}px`;
    });
    styles['--mv-series-import-total-width'] = `${Object.values(
      fittedWidths
    ).reduce((sum, width) => sum + width, 0)}px`;
    return styles as React.CSSProperties;
  }, [fittedWidths]);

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

  const hasSelectItems = useHasItems();

  useEnsureImportSeriesItems(items);

  if (!items.length || !hasSelectItems) {
    return null;
  }

  return (
    <div ref={widthRef} style={sizingStyle}>
      <VirtualTable
        horizontalScrollerRef={horizontalScrollerRef}
        Header={
          <ImportSeriesHeader
            allSelected={allSelected}
            allUnselected={allUnselected}
            columnWidths={fittedWidths}
            onSelectAllChange={handleSelectAllChange}
            onColumnCommit={commitColumnResize}
          />
        }
        itemCount={items.length}
        itemData={{
          items,
        }}
        isSmallScreen={isSmallScreen}
        listRef={listRef}
        rowHeight={ROW_HEIGHT}
        Row={Row}
        scrollerRef={scrollerRef}
        contentMinWidth="var(--mv-series-import-total-width)"
      />
    </div>
  );
}

export default ImportSeriesTable;
