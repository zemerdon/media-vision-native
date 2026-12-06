import { throttle } from 'lodash';
import React, { RefObject, useEffect, useMemo, useRef, useState } from 'react';
import { FixedSizeList as List, ListChildComponentProps } from 'react-window';
import useMeasure from 'Helpers/Hooks/useMeasure';
import { SortDirection } from 'Helpers/Props/sortDirections';
import Movie from 'Movie/Movie';
import { useMovieOverviewOptions } from 'Movie/movieOptionsStore';
import dimensions from 'Styles/Variables/dimensions';
import getIndexOfFirstCharacter from 'Utilities/Array/getIndexOfFirstCharacter';
import MovieIndexOverview from './MovieIndexOverview';

const columnPadding = parseInt(dimensions.seriesIndexColumnPadding);
const columnPaddingSmallScreen = parseInt(
  dimensions.seriesIndexColumnPaddingSmallScreen
);
const progressBarHeight = parseInt(dimensions.progressBarSmallHeight);
const detailedProgressBarHeight = parseInt(dimensions.progressBarMediumHeight);
const bodyPadding = parseInt(dimensions.pageContentBodyPadding);
const bodyPaddingSmallScreen = parseInt(
  dimensions.pageContentBodyPaddingSmallScreen
);

interface RowItemData {
  items: Movie[];
  sortKey: string;
  sortDirection?: SortDirection;
  posterWidth: number;
  posterHeight: number;
  rowHeight: number;
  isSelectMode: boolean;
  isSmallScreen: boolean;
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

function Row({ index, style, data }: ListChildComponentProps<RowItemData>) {
  const { items, ...otherData } = data;

  if (index >= items.length) {
    return null;
  }

  return (
    <div style={style}>
      <MovieIndexOverview movieId={items[index].id} {...otherData} />
    </div>
  );
}

function getWindowScrollTopPosition() {
  return document.documentElement.scrollTop || document.body.scrollTop || 0;
}

function MovieIndexOverviews({
  items,
  sortKey,
  jumpToCharacter,
  scrollerRef,
  isSelectMode,
  isSmallScreen,
}: Props) {
  const { size: posterSize, detailedProgressBar } = useMovieOverviewOptions();
  const listRef = useRef<List>(null);
  const [measureRef, bounds] = useMeasure();
  const [size, setSize] = useState({ width: 0, height: 0 });

  const posterWidth = useMemo(() => {
    const maximumPosterWidth = isSmallScreen ? 152 : 162;

    if (posterSize === 'large') {
      return maximumPosterWidth;
    }

    if (posterSize === 'medium') {
      return Math.floor(maximumPosterWidth * 0.75);
    }

    return Math.floor(maximumPosterWidth * 0.5);
  }, [isSmallScreen, posterSize]);

  const posterHeight = useMemo(
    () => Math.ceil((250 / 170) * posterWidth),
    [posterWidth]
  );

  const rowHeight = useMemo(() => {
    return (
      posterHeight +
      (detailedProgressBar ? detailedProgressBarHeight : progressBarHeight) +
      (isSmallScreen ? columnPaddingSmallScreen : columnPadding)
    );
  }, [detailedProgressBar, isSmallScreen, posterHeight]);

  useEffect(() => {
    const current = scrollerRef.current as HTMLElement;

    if (isSmallScreen) {
      setSize({ width: window.innerWidth, height: window.innerHeight });
      return;
    }

    if (current) {
      const padding =
        (isSmallScreen ? bodyPaddingSmallScreen : bodyPadding) - 5;
      setSize({
        width: current.clientWidth - padding * 2,
        height: window.innerHeight,
      });
    }
  }, [bounds, isSmallScreen, scrollerRef]);

  useEffect(() => {
    const currentScrollerRef = scrollerRef.current as HTMLElement;
    const currentScrollListener = isSmallScreen ? window : currentScrollerRef;

    const handleScroll = throttle(() => {
      const { offsetTop = 0 } = currentScrollerRef;
      const scrollTop =
        (isSmallScreen
          ? getWindowScrollTopPosition()
          : currentScrollerRef.scrollTop) - offsetTop;

      listRef.current?.scrollTo(scrollTop);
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
      let scrollTop = index * rowHeight;

      if (scrollTop > 0) {
        scrollTop += 57;
      }

      listRef.current?.scrollTo(scrollTop);
      scrollerRef.current?.scrollTo(0, scrollTop);
    }
  }, [items, jumpToCharacter, rowHeight, scrollerRef]);

  return (
    <div ref={measureRef}>
      <List<RowItemData>
        ref={listRef}
        style={{ width: '100%', height: '100%', overflow: 'none' }}
        width={size.width}
        height={size.height}
        itemCount={items.length}
        itemSize={rowHeight}
        itemData={{
          items,
          sortKey,
          posterWidth,
          posterHeight,
          rowHeight,
          isSelectMode,
          isSmallScreen,
        }}
      >
        {Row}
      </List>
    </div>
  );
}

export default MovieIndexOverviews;
