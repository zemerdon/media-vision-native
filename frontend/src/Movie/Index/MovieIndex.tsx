import React, { useCallback, useMemo, useRef, useState } from 'react';
import { useAppDimension } from 'App/appStore';
import { SelectProvider } from 'App/Select/SelectContext';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting, useExecuteCommand } from 'Commands/useCommands';
import Alert from 'Components/Alert';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageJumpBar, { PageJumpBarItems } from 'Components/Page/PageJumpBar';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarBackButton from 'Components/Page/Toolbar/PageToolbarBackButton';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import TableOptionsModalWrapper from 'Components/Table/TableOptions/TableOptionsModalWrapper';
import { useCustomFiltersList } from 'Filters/useCustomFilters';
import { align, icons, kinds } from 'Helpers/Props';
import { DESCENDING } from 'Helpers/Props/sortDirections';
import {
  setMovieOption,
  setMovieSort,
  setMovieTableOptions,
  useMovieOptions,
} from 'Movie/movieOptionsStore';
import MovieParseToolbarButton from 'Movie/Parse/MovieParseToolbarButton';
import { MOVIE_FILTERS, useMovieIndex } from 'Movie/useMovieIndex';
import styles from 'Series/Index/SeriesIndex.css';
import NativeBackupImportModal from 'System/Backup/NativeBackupImportModal';
import { TableOptionsChangePayload } from 'typings/Table';
import getTitleSortValue from 'Utilities/String/getTitleSortValue';
import translate from 'Utilities/String/translate';
import MovieIndexFilterMenu from './Menus/MovieIndexFilterMenu';
import MovieIndexSortMenu from './Menus/MovieIndexSortMenu';
import MovieIndexViewMenu from './Menus/MovieIndexViewMenu';
import MovieIndexFooter from './MovieIndexFooter';
import MovieIndexRefreshMoviesButton from './MovieIndexRefreshMoviesButton';
import NoMovies from './NoMovies';
import MovieIndexOverviews from './Overview/MovieIndexOverviews';
import MovieIndexOverviewOptionsModal from './Overview/Options/MovieIndexOverviewOptionsModal';
import MovieIndexPosters from './Posters/MovieIndexPosters';
import MovieIndexPosterOptionsModal from './Posters/Options/MovieIndexPosterOptionsModal';
import MovieIndexSelectAllButton from './Select/MovieIndexSelectAllButton';
import MovieIndexSelectAllMenuItem from './Select/MovieIndexSelectAllMenuItem';
import MovieIndexSelectFooter from './Select/MovieIndexSelectFooter';
import MovieIndexSelectModeButton from './Select/MovieIndexSelectModeButton';
import MovieIndexSelectModeMenuItem from './Select/MovieIndexSelectModeMenuItem';
import MovieIndexTable from './Table/MovieIndexTable';
import MovieIndexTableOptions from './Table/MovieIndexTableOptions';

function getViewComponent(view: string) {
  if (view === 'posters') {
    return MovieIndexPosters;
  }

  if (view === 'overview') {
    return MovieIndexOverviews;
  }

  return MovieIndexTable;
}

function MovieIndexContent() {
  const {
    isLoading: isFetching,
    isFetched,
    isError: error,
    data,
    totalItems,
  } = useMovieIndex();

  const { selectedFilterKey, sortKey, sortDirection, view, columns } =
    useMovieOptions();

  const customFilters = useCustomFiltersList('movie');
  const executeCommand = useExecuteCommand();
  const isMovieRssSyncExecuting = useCommandExecuting(
    CommandNames.MovieRssSync
  );
  const isSmallScreen = useAppDimension('isSmallScreen');
  const scrollerRef = useRef<HTMLDivElement>(null);
  const [isOptionsModalOpen, setIsOptionsModalOpen] = useState(false);
  const [isDatabaseImportOpen, setIsDatabaseImportOpen] = useState(false);

  const openDatabaseImport = useCallback(() => {
    setIsDatabaseImportOpen(true);
  }, []);

  const closeDatabaseImport = useCallback(() => {
    setIsDatabaseImportOpen(false);
  }, []);

  const [jumpToCharacter, setJumpToCharacter] = useState<string | undefined>(
    undefined
  );
  const [isSelectMode, setIsSelectMode] = useState(false);

  const onRssSyncPress = useCallback(() => {
    executeCommand({
      name: CommandNames.MovieRssSync,
    });
  }, [executeCommand]);

  const onSelectModePress = useCallback(() => {
    setIsSelectMode((current) => !current);
  }, []);

  const onTableOptionChange = useCallback(
    (
      payload: TableOptionsChangePayload & {
        tableOptions?: {
          showPosters?: boolean;
          showSearchAction?: boolean;
        };
      }
    ) => {
      if (payload.tableOptions) {
        setMovieTableOptions(payload.tableOptions);
      } else if (payload.columns) {
        setMovieOption('columns', payload.columns);
      }
    },
    []
  );

  const onViewSelect = useCallback((value: string) => {
    setMovieOption('view', value);
    scrollerRef.current?.scrollTo(0, 0);
  }, []);

  const onSortSelect = useCallback((value: string) => {
    setMovieSort({ sortKey: value });
  }, []);

  const onFilterSelect = useCallback((value: string | number) => {
    setMovieOption('selectedFilterKey', value);
  }, []);

  const onOptionsPress = useCallback(() => {
    setIsOptionsModalOpen(true);
  }, []);

  const onOptionsModalClose = useCallback(() => {
    setIsOptionsModalOpen(false);
  }, []);

  const onJumpBarItemPress = useCallback((character: string) => {
    setJumpToCharacter(character);
  }, []);

  const onScroll = useCallback(() => {
    setJumpToCharacter(undefined);
  }, []);

  const jumpBarItems: PageJumpBarItems = useMemo(() => {
    if (sortKey !== 'sortTitle') {
      return {
        characters: {},
        order: [],
      };
    }

    const characters = data.reduce((acc: Record<string, number>, item) => {
      let char = getTitleSortValue(item.sortTitle || item.title)
        .charAt(0)
        .toUpperCase();

      if (!isNaN(Number(char))) {
        char = '#';
      }

      acc[char] = (acc[char] ?? 0) + 1;
      return acc;
    }, {});

    const order = Object.keys(characters).sort();

    if (sortDirection === DESCENDING) {
      order.reverse();
    }

    return {
      characters,
      order,
    };
  }, [data, sortDirection, sortKey]);

  const ViewComponent = useMemo(() => getViewComponent(view), [view]);
  const isLoaded = !!(!error && isFetched && data.length);
  const hasNoMovies = !totalItems;

  return (
    <PageContent title={translate('Movies')}>
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarBackButton fallback="/movies" />
          <PageToolbarSeparator />
          <MovieIndexRefreshMoviesButton
            isSelectMode={isSelectMode}
            selectedFilterKey={selectedFilterKey}
          />

          <PageToolbarButton
            label={translate('RssSync')}
            iconName={icons.RSS}
            isSpinning={isMovieRssSyncExecuting}
            isDisabled={hasNoMovies}
            onPress={onRssSyncPress}
          />

          <PageToolbarSeparator />

          <MovieIndexSelectModeButton
            label={
              isSelectMode
                ? translate('StopSelecting')
                : translate('SelectMovies')
            }
            iconName={isSelectMode ? icons.SERIES_ENDED : icons.CHECK}
            isSelectMode={isSelectMode}
            overflowComponent={MovieIndexSelectModeMenuItem}
            onPress={onSelectModePress}
          />

          <MovieIndexSelectAllButton
            label="SelectAll"
            isSelectMode={isSelectMode}
            overflowComponent={MovieIndexSelectAllMenuItem}
          />

          <PageToolbarSeparator />
          <PageToolbarButton
            label="Import Radarr database"
            iconName={icons.BACKUP}
            onPress={openDatabaseImport}
          />
          <MovieParseToolbarButton />
        </PageToolbarSection>

        <PageToolbarSection alignContent={align.RIGHT} collapseButtons={false}>
          {view === 'table' ? (
            <TableOptionsModalWrapper
              columns={columns}
              optionsComponent={MovieIndexTableOptions}
              onTableOptionChange={onTableOptionChange}
            >
              <PageToolbarButton
                label={translate('Options')}
                iconName={icons.TABLE}
              />
            </TableOptionsModalWrapper>
          ) : (
            <PageToolbarButton
              label={translate('Options')}
              iconName={view === 'posters' ? icons.POSTER : icons.OVERVIEW}
              isDisabled={hasNoMovies}
              onPress={onOptionsPress}
            />
          )}

          <PageToolbarSeparator />

          <MovieIndexViewMenu
            view={view}
            isDisabled={hasNoMovies}
            onViewSelect={onViewSelect}
          />

          <MovieIndexSortMenu
            sortKey={sortKey}
            sortDirection={sortDirection}
            isDisabled={hasNoMovies}
            onSortSelect={onSortSelect}
          />

          <MovieIndexFilterMenu
            selectedFilterKey={selectedFilterKey}
            filters={MOVIE_FILTERS}
            customFilters={customFilters}
            isDisabled={hasNoMovies}
            onFilterSelect={onFilterSelect}
          />
        </PageToolbarSection>
      </PageToolbar>

      <div className={styles.pageContentBodyWrapper}>
        <PageContentBody
          ref={scrollerRef}
          className={styles.contentBody}
          // eslint-disable-next-line @typescript-eslint/ban-ts-comment
          // @ts-ignore
          innerClassName={styles[`${view}InnerContentBody`]}
          scrollPositionKey="movieIndex"
          onScroll={onScroll}
        >
          {isFetching && !isFetched ? <LoadingIndicator /> : null}

          {!isFetching && error ? (
            <Alert kind={kinds.DANGER}>{translate('MovieLoadError')}</Alert>
          ) : null}

          {isLoaded ? (
            <div className={styles.contentBodyContainer}>
              <ViewComponent
                scrollerRef={scrollerRef}
                items={data}
                sortKey={sortKey}
                sortDirection={sortDirection}
                jumpToCharacter={jumpToCharacter}
                isSelectMode={isSelectMode}
                isSmallScreen={isSmallScreen}
              />

              <MovieIndexFooter />
            </div>
          ) : null}

          {!error && isFetched && !data.length ? (
            <NoMovies totalItems={totalItems} />
          ) : null}
        </PageContentBody>

        {isLoaded && !!jumpBarItems.order.length ? (
          <PageJumpBar items={jumpBarItems} onItemPress={onJumpBarItemPress} />
        ) : null}
      </div>

      {isSelectMode ? <MovieIndexSelectFooter /> : null}

      {view === 'posters' ? (
        <MovieIndexPosterOptionsModal
          isOpen={isOptionsModalOpen}
          onModalClose={onOptionsModalClose}
        />
      ) : null}

      {view === 'overview' ? (
        <MovieIndexOverviewOptionsModal
          isOpen={isOptionsModalOpen}
          onModalClose={onOptionsModalClose}
        />
      ) : null}

      <NativeBackupImportModal
        sourceManager="Radarr"
        isOpen={isDatabaseImportOpen}
        onModalClose={closeDatabaseImport}
      />
    </PageContent>
  );
}

function MovieIndex() {
  const { data } = useMovieIndex();

  return (
    <SelectProvider items={data}>
      <MovieIndexContent />
    </SelectProvider>
  );
}

export default MovieIndex;
