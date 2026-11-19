import { throttle } from 'lodash';
import React, { RefObject, useEffect, useMemo, useRef, useState } from 'react';
import { FixedSizeGrid as Grid, GridChildComponentProps } from 'react-window';
import useMeasure from 'Helpers/Hooks/useMeasure';
import { SortDirection } from 'Helpers/Props/sortDirections';
import Movie from 'Movie/Movie';
import { useMoviePosterOptions } from 'Movie/movieOptionsStore';
import dimensions from 'Styles/Variables/dimensions';
import getIndexOfFirstCharacter from 'Utilities/Array/getIndexOfFirstCharacter';
import MovieIndexPoster from './MovieIndexPoster';

const bodyPadding = parseInt(dimensions.pageContentBodyPadding);
const bodyPaddingSmallScreen = parseInt(
  dimensions.pageContentBodyPaddingSmallScreen
);
const columnPadding = parseInt(dimensions.seriesIndexColumnPadding);
const columnPaddingSmallScreen = parseInt(
  dimensions.seriesIndexColumnPaddingSmallScreen
);
const progressBarHeight = parseInt(dimensions.progressBarSmallHeight);
const detailedProgressBarHeight = parseInt(dimensions.progressBarMediumHeight);

const ADDITIONAL_COLUMN_COUNT: Record<string, number> = {
  small: 3,
  medium: 2,
  large: 1,
};

interface CellItemData {
  layout: {
    columnCount: number;
    padding: number;
    posterWidth: number;
    posterHeight: number;
  };
  items: Movie[];
  sortKey: string;
  sortDirection?: SortDirection;
  isSelectMode: boolean;
}

interface Props {
  items: Movie[];
  sortKey: string;
  jumpToCharacter?: string;
  scrollTop?: number;
  scrollerRef: RefObject<HTMLElement>;
  isSelectMode: boolean;
  isSmallScreen: boolean;
}

function Cell({
  columnIndex,
  rowIndex,
  style,
  data,
}: GridChildComponentProps<CellItemData>) {
  const { layout, items, sortKey, isSelectMode } = data;
  const { columnCount, padding, posterWidth, posterHeight } = layout;
  const index = rowIndex * columnCount + columnIndex;

  if (index >= items.length) {
    return null;
  }

  const movie = items[index];

  return (
    <div style={{ padding, ...style }}>
      <MovieIndexPoster
        movieId={movie.id}
        sortKey={sortKey}
        isSelectMode={isSelectMode}
        posterWidth={posterWidth}
        posterHeight={posterHeight}
      />
    </div>
  );
}

function getWindowScrollTopPosition() {
  return document.documentElement.scrollTop || document.body.scrollTop || 0;
}

function MovieIndexPosters({
  scrollerRef,
  items,
  sortKey,
  jumpToCharacter,
  isSelectMode,
  isSmallScreen,
}: Props) {
  const {
    detailedProgressBar,
    showTitle,
    showMonitored,
    showQualityProfile,
    showTags,
    size: posterSize,
  } = useMoviePosterOptions();
  const ref = useRef<Grid>(null);
  const [measureRef, bounds] = useMeasure();
  const [size, setSize] = useState({ width: 0, height: 0 });

  const columnWidth = useMemo(() => {
    const maximumColumnWidth = isSmallScreen ? 172 : 182;
    const columns = Math.max(Math.floor(size.width / maximumColumnWidth), 1);
    const remainder = size.width % maximumColumnWidth;

    return remainder === 0
      ? maximumColumnWidth
      : Math.floor(
          size.width / (columns + ADDITIONAL_COLUMN_COUNT[posterSize])
        );
  }, [isSmallScreen, posterSize, size.width]);

  const columnCount = useMemo(
    () => Math.max(Math.floor(size.width / columnWidth), 1),
    [size.width, columnWidth]
  );

  const padding = isSmallScreen ? columnPaddingSmallScreen : columnPadding;
  const posterWidth = columnWidth - padding * 2;
  const posterHeight = Math.ceil((250 / 170) * posterWidth);

  const rowHeight = useMemo(() => {
    const heights = [
      posterHeight,
      detailedProgressBar ? detailedProgressBarHeight : progressBarHeight,
      19,
      isSmallScreen ? columnPaddingSmallScreen : columnPadding,
    ];

    if (showTitle) {
      heights.push(19);
    }

    if (showMonitored) {
      heights.push(19);
    }

    if (showQualityProfile) {
      heights.push(19);
    }

    if (showTags) {
      heights.push(21);
    }

    if (
      ['year', 'added', 'movieFileCount', 'path', 'sizeOnDisk'].includes(
        sortKey
      )
    ) {
      heights.push(19);
    }

    if (sortKey === 'qualityProfileId' && !showQualityProfile) {
      heights.push(19);
    }

    if (sortKey === 'tags' && !showTags) {
      heights.push(21);
    }

    return heights.reduce((acc, height) => acc + height, 0);
  }, [
    detailedProgressBar,
    isSmallScreen,
    posterHeight,
    showMonitored,
    showQualityProfile,
    showTags,
    showTitle,
    sortKey,
  ]);

  useEffect(() => {
    const current = scrollerRef.current;

    if (isSmallScreen) {
      const paddingValue = bodyPaddingSmallScreen - 5;
      setSize({
        width: window.innerWidth - paddingValue * 2,
        height: window.innerHeight,
      });
      return;
    }

    if (current) {
      const finalWidth = current.clientWidth - (bodyPadding - 5) * 2;

      if (Math.abs(size.width - finalWidth) >= 20) {
        setSize({ width: finalWidth, height: window.innerHeight });
      }
    }
  }, [bounds, isSmallScreen, scrollerRef, size.width]);

  useEffect(() => {
    const currentScrollerRef = scrollerRef.current as HTMLElement;
    const currentScrollListener = isSmallScreen ? window : currentScrollerRef;

    const handleScroll = throttle(() => {
      const { offsetTop = 0 } = currentScrollerRef;
      const scrollTop =
        (isSmallScreen
          ? getWindowScrollTopPosition()
          : currentScrollerRef.scrollTop) - offsetTop;

      ref.current?.scrollTo({ scrollLeft: 0, scrollTop });
    }, 10);

    currentScrollListener.addEventListener('scroll', handleScroll);

    return () => {
      handleScroll.cancel();
      currentScrollListener?.removeEventListener('scroll', handleScroll);
    };
  }, [isSmallScreen, scrollerRef]);

  useEffect(() => {
    if (!jumpToCharacter) {
      return;
    }

    const index = getIndexOfFirstCharacter(items, jumpToCharacter);

    if (index != null) {
      const rowIndex = Math.floor(index / columnCount);
      const scrollTop = rowIndex * rowHeight + padding;
      ref.current?.scrollTo({ scrollLeft: 0, scrollTop });
      scrollerRef.current?.scrollTo(0, scrollTop);
    }
  }, [columnCount, items, jumpToCharacter, padding, rowHeight, scrollerRef]);

  return (
    <div ref={measureRef}>
      <Grid<CellItemData>
        ref={ref}
        style={{ width: '100%', height: '100%', overflow: 'none' }}
        width={size.width}
        height={size.height}
        columnCount={columnCount}
        columnWidth={columnWidth}
        rowCount={Math.ceil(items.length / columnCount)}
        rowHeight={rowHeight}
        itemData={{
          layout: { columnCount, padding, posterWidth, posterHeight },
          items,
          sortKey,
          isSelectMode,
        }}
      >
        {Cell}
      </Grid>
    </div>
  );
}

export default MovieIndexPosters;
