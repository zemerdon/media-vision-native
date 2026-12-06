import React, { useCallback, useMemo, useState } from 'react';
import { SelectProvider, useSelect } from 'App/Select/SelectContext';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting, useExecuteCommand } from 'Commands/useCommands';
import Alert from 'Components/Alert';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableOptionsModalWrapper from 'Components/Table/TableOptions/TableOptionsModalWrapper';
import { align, icons, kinds } from 'Helpers/Props';
import MovieManualImportModal from 'Movie/ManualImport/MovieManualImportModal';
import { useMovieQualityProfiles } from 'Movie/Quality/useMovieQualityProfiles';
import { useBulkEditMovies } from 'Movie/useMovies';
import { CheckInputChanged } from 'typings/inputs';
import { TableOptionsChangePayload } from 'typings/Table';
import translate from 'Utilities/String/translate';
import MovieWanted from './MovieWanted';
import MovieWantedRow from './MovieWantedRow';
import { useMovieMissing } from './useMovieWanted';

const DEFAULT_COLUMNS: Column[] = [
  { name: 'movie', label: () => translate('Movie'), isVisible: true },
  { name: 'year', label: () => translate('Year'), isVisible: true },
  {
    name: 'qualityProfile',
    label: () => translate('QualityProfile'),
    isVisible: true,
  },
  { name: 'quality', label: () => translate('Quality'), isVisible: true },
  { name: 'size', label: () => translate('Size'), isVisible: true },
  { name: 'status', label: () => translate('Status'), isVisible: true },
  { name: 'actions', label: '', isVisible: true, isModifiable: 'disabled' },
];

function MovieMissingContent() {
  const wanted = useMovieMissing();
  const { data: profiles } = useMovieQualityProfiles();
  const executeCommand = useExecuteCommand();
  const isSearching = useCommandExecuting(CommandNames.MovieSearch);
  const [columns, setColumns] = useState(DEFAULT_COLUMNS);
  const [isConfirmSearchAllOpen, setIsConfirmSearchAllOpen] = useState(false);
  const [isManualImportOpen, setIsManualImportOpen] = useState(false);
  const {
    allSelected,
    allUnselected,
    anySelected,
    selectAll,
    unselectAll,
    useSelectedIds,
  } = useSelect<MovieWanted>();
  const selectedIds = useSelectedIds();

  const { editMovies, isEditingMovies } = useBulkEditMovies(() => {
    wanted.refetch();
  });

  const profileNames = useMemo(
    () => new Map(profiles.map((profile) => [profile.id, profile.name])),
    [profiles]
  );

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

  const runSearch = useCallback(
    (movieIds: number[]) => {
      if (!movieIds.length) {
        return;
      }

      executeCommand(
        {
          name: CommandNames.MovieSearch,
          movieIds,
        },
        () => wanted.refetch()
      );
    },
    [executeCommand, wanted]
  );

  const handleSearchSelected = useCallback(() => {
    runSearch(selectedIds);
  }, [runSearch, selectedIds]);

  const handleSearchAllPress = useCallback(() => {
    setIsConfirmSearchAllOpen(true);
  }, []);

  const handleSearchAllConfirm = useCallback(() => {
    runSearch(wanted.data.map((item) => item.id));
    setIsConfirmSearchAllOpen(false);
  }, [runSearch, wanted.data]);

  const handleSearchAllClose = useCallback(() => {
    setIsConfirmSearchAllOpen(false);
  }, []);

  const handleSearchOne = useCallback(
    (movieId: number) => {
      runSearch([movieId]);
    },
    [runSearch]
  );

  const handleUnmonitorSelected = useCallback(() => {
    editMovies({
      movieIds: selectedIds,
      monitored: false,
    });
  }, [editMovies, selectedIds]);

  const handleManualImportPress = useCallback(() => {
    setIsManualImportOpen(true);
  }, []);

  const handleManualImportClose = useCallback(() => {
    setIsManualImportOpen(false);
    wanted.refetch();
  }, [wanted]);

  const handleTableOptionChange = useCallback(
    (payload: TableOptionsChangePayload) => {
      if (payload.columns) {
        setColumns(payload.columns);
      }
    },
    []
  );

  return (
    <PageContent title={translate('Missing')}>
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarButton
            label={
              anySelected ? translate('SearchSelected') : translate('SearchAll')
            }
            iconName={icons.SEARCH}
            isDisabled={isSearching || !wanted.data.length}
            isSpinning={isSearching}
            onPress={anySelected ? handleSearchSelected : handleSearchAllPress}
          />

          <PageToolbarSeparator />

          <PageToolbarButton
            label={translate('UnmonitorSelected')}
            iconName={icons.UNMONITORED}
            isDisabled={!anySelected}
            isSpinning={isEditingMovies}
            onPress={handleUnmonitorSelected}
          />

          <PageToolbarSeparator />

          <PageToolbarButton
            label={translate('ManualImport')}
            iconName={icons.INTERACTIVE}
            onPress={handleManualImportPress}
          />
        </PageToolbarSection>

        <PageToolbarSection alignContent={align.RIGHT}>
          <TableOptionsModalWrapper
            columns={columns}
            onTableOptionChange={handleTableOptionChange}
          >
            <PageToolbarButton
              label={translate('Options')}
              iconName={icons.TABLE}
            />
          </TableOptionsModalWrapper>
        </PageToolbarSection>
      </PageToolbar>

      <PageContentBody>
        {wanted.isFetching && !wanted.isFetched ? <LoadingIndicator /> : null}

        {!wanted.isFetching && wanted.error ? (
          <Alert kind={kinds.DANGER}>{translate('MissingLoadError')}</Alert>
        ) : null}

        {wanted.isFetched && !wanted.error && !wanted.data.length ? (
          <Alert kind={kinds.INFO}>{translate('MissingNoItems')}</Alert>
        ) : null}

        {wanted.isFetched && !wanted.error && wanted.data.length ? (
          <Table
            selectAll={true}
            allSelected={allSelected}
            allUnselected={allUnselected}
            columns={columns}
            onTableOptionChange={handleTableOptionChange}
            onSelectAllChange={handleSelectAllChange}
          >
            <TableBody>
              {wanted.data.map((item) => (
                <MovieWantedRow
                  key={item.id}
                  item={item}
                  columns={columns}
                  qualityProfileName={
                    profileNames.get(item.qualityProfileId) ?? '-'
                  }
                  status={translate('Missing')}
                  onSearchPress={handleSearchOne}
                />
              ))}
            </TableBody>
          </Table>
        ) : null}
      </PageContentBody>

      <ConfirmModal
        isOpen={isConfirmSearchAllOpen}
        kind={kinds.DANGER}
        title={translate('SearchAll')}
        message={translate('SearchForAllMissingMoviesConfirmation', {
          count: wanted.data.length,
        })}
        confirmLabel={translate('Search')}
        onConfirm={handleSearchAllConfirm}
        onCancel={handleSearchAllClose}
      />

      <MovieManualImportModal
        isOpen={isManualImportOpen}
        onModalClose={handleManualImportClose}
      />
    </PageContent>
  );
}

function MovieMissingPage() {
  const { data } = useMovieMissing();

  return (
    <SelectProvider<MovieWanted> items={data}>
      <MovieMissingContent />
    </SelectProvider>
  );
}

export default MovieMissingPage;
