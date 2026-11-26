import React, { RefObject, useEffect, useMemo, useRef } from 'react';
import { FixedSizeList, ListChildComponentProps } from 'react-window';
import Column from 'Components/Table/Column';
import getUiTableRowHeight from 'Components/Table/getUiTableRowHeight';
import VirtualTable from 'Components/Table/VirtualTable';
import { SortDirection } from 'Helpers/Props/sortDirections';
import Movie from 'Movie/Movie';
import { useMovieOption, useMovieTableOptions } from 'Movie/movieOptionsStore';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import getIndexOfFirstCharacter from 'Utilities/Array/getIndexOfFirstCharacter';
import MovieIndexRow from './MovieIndexRow';
import MovieIndexTableHeader from './MovieIndexTableHeader';
import styles from './MovieIndexTable.css';

interface RowItemData {
  items: Movie[];
  columns: Column[];
  isSelectMode: boolean;
}

interface Props {
  items: Movie[];
  sortKey: string;
  sortDirection?: SortDirection;
  jumpToCharacter?: string;
  scrollerRef: RefObject<HTMLElement>;
  isSelectMode: boolean;
  isSmallScreen: boolean;
}

function Row({ index, style, data }: ListChildComponentProps<RowItemData>) {
  const { items, columns, isSelectMode } = data;

  if (index >= items.length) {
    return null;
  }

  return (
    <div
      style={{ display: 'flex', justifyContent: 'space-between', ...style }}
      className={styles.row}
    >
      <MovieIndexRow
        movieId={items[index].id}
        columns={columns}
        isSelectMode={isSelectMode}
      />
    </div>
  );
}

function MovieIndexTable({
  items,
  sortKey,
  sortDirection,
  jumpToCharacter,
  isSelectMode,
  isSmallScreen,
  scrollerRef,
}: Props) {
  const columns = useMovieOption('columns');
  const { showPosters } = useMovieTableOptions();
  const listRef = useRef<FixedSizeList<RowItemData>>(null);
  const uiSettings = useUiSettingsValues();
  const rowHeight = useMemo(
    () => getUiTableRowHeight(
      uiSettings?.layoutDensity, showPosters, isSmallScreen, uiSettings?.uiFontSize
    ),
    [uiSettings?.layoutDensity, uiSettings?.uiFontSize, showPosters, isSmallScreen]
  );

  useEffect(() => {
    if (!jumpToCharacter) {
      return;
    }

    const index = getIndexOfFirstCharacter(items, jumpToCharacter);

    if (index != null) {
      let scrollTop = index * rowHeight;

      if (scrollTop > 0) {
        scrollTop += 57;
      }

      listRef.current?.scrollTo(scrollTop);
      scrollerRef.current?.scrollTo(0, scrollTop);
    }
  }, [items, jumpToCharacter, rowHeight, scrollerRef]);

  return (
    <VirtualTable
      Header={
        <MovieIndexTableHeader
          columns={columns}
          sortKey={sortKey}
          sortDirection={sortDirection}
          isSelectMode={isSelectMode}
        />
      }
      itemCount={items.length}
      itemData={{ items, columns, isSelectMode }}
      isSmallScreen={isSmallScreen}
      listRef={listRef}
      rowHeight={rowHeight}
      Row={Row}
      scrollerRef={scrollerRef}
    />
  );
}

export default MovieIndexTable;
