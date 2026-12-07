/* eslint-disable react/jsx-no-bind, no-nested-ternary -- Legacy import controls retain intentional inline handlers. */
import { useQueryClient } from '@tanstack/react-query';
import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import { useParams } from 'react-router';
import Alert from 'Components/Alert';
import CheckInput from 'Components/Form/CheckInput';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import Column from 'Components/Table/Column';
import { fitLibraryImportColumns } from 'Components/Table/fitLibraryImportColumns';
import importControlsStyles from 'Components/Table/LibraryImportControls.css';
import { matchesLibraryImportFilter } from 'Components/Table/libraryImportFilter';
import {
  DEFAULT_LIBRARY_IMPORT_MATCHING_MODE,
  isPermissiveMatchUnverified,
  LibraryImportMatchingMode,
} from 'Components/Table/libraryImportSelection';
import LibraryImportShow from 'Components/Table/LibraryImportShow';
import LibraryImportSummary from 'Components/Table/LibraryImportSummary';
import SyncedHorizontalScrollbar from 'Components/Table/SyncedHorizontalScrollbar';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import useLibraryImportFilter from 'Components/Table/useLibraryImportFilter';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useMeasure from 'Helpers/Hooks/useMeasure';
import { kinds } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import { useMovieQualityProfiles } from 'Movie/Quality/useMovieQualityProfiles';
import { useMovieRootFolders } from 'Movie/RootFolder/useMovieRootFolders';
import {
  getMovieExternalIdentityKeys,
  getMovieIdentityKey,
} from 'Movie/useExistingMovie';
import { useMovies } from 'Movie/useMovies';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import { applyMovieImportPreference } from './movieImportMatchingMode';
import { isMovieImportReviewRow } from './movieImportReview';
import MovieLibraryImportRow, {
  MovieImportRowState,
} from './MovieLibraryImportRow';
import styles from './MovieImportRoot.css';

const LOOKUP_PARALLELISM = 3;
const IMPORT_PREFERENCE_KEY = 'mv-movie-import-preference';

function readSelectionMode(): boolean {
  try {
    return localStorage.getItem(IMPORT_PREFERENCE_KEY) === 'selection';
  } catch {
    return false;
  }
}

const SHORT_FILMS_STORAGE_KEY = 'mv-movie-import-include-short-films';

function readIncludeShortFilms(): boolean {
  try {
    return localStorage.getItem(SHORT_FILMS_STORAGE_KEY) === 'true';
  } catch {
    return false;
  }
}

function isManualRow(row: MovieImportRowState | undefined): boolean {
  return !!(row?.manualChoice || row?.savedManualSearch);
}

function resetAutomaticRows(rows: Record<string, MovieImportRowState>) {
  return Object.fromEntries(
    Object.entries(rows).map(([path, row]) => [
      path,
      isManualRow(row)
        ? row
        : {
            folderEvidence: row.folderEvidence,
            monitored: row.monitored,
            qualityProfileId: row.qualityProfileId,
            selected: false,
          },
    ])
  );
}

// New compact widths retain the 52px row height and 10px resize steps.
const COLUMN_STORAGE_KEY = 'mv-movie-import-column-widths-v4';
const LEGACY_COLUMN_STORAGE_KEY = 'mv-movie-import-column-widths-v3';
const LEGACY_DEFAULT_COLUMN_WIDTHS: Record<string, number> = {
  select: 55,
  folder: 330,
  search: 220,
  match: 540,
  monitored: 195,
  qualityProfile: 230,
  actions: 115,
};
const DEFAULT_COLUMN_WIDTHS: Record<string, number> = {
  select: 48,
  folder: 238,
  search: 158,
  match: 290,
  monitored: 124,
  qualityProfile: 178,
  actions: 95,
};

function readColumnWidths(): Record<string, number> {
  try {
    const current = localStorage.getItem(COLUMN_STORAGE_KEY);
    const saved = JSON.parse(
      current ?? localStorage.getItem(LEGACY_COLUMN_STORAGE_KEY) ?? '{}'
    );

    if (saved && typeof saved === 'object') {
      const widths = { ...DEFAULT_COLUMN_WIDTHS };

      for (const name of Object.keys(widths)) {
        if (
          Number.isFinite(saved[name]) &&
          saved[name] >= 55 &&
          saved[name] <= 2500 &&
          (current !== null ||
            saved[name] !== LEGACY_DEFAULT_COLUMN_WIDTHS[name])
        ) {
          widths[name] = saved[name];
        }
      }

      return widths;
    }
  } catch {
    // Disabled localStorage and malformed preferences use sensible defaults.
  }

  return { ...DEFAULT_COLUMN_WIDTHS };
}

interface LookupWork {
  active: string[];
  pending: string[];
  done: number;
  total: number;
}

const idleWork = (): LookupWork => ({
  active: [],
  pending: [],
  done: 0,
  total: 0,
});

const importColumns: Column[] = [
  { name: 'select', label: 'Select', isVisible: true },
  { name: 'folder', label: () => translate('Folder'), isVisible: true },
  { name: 'search', label: () => translate('Search'), isVisible: true },
  { name: 'match', label: () => translate('Match'), isVisible: true },
  { name: 'monitored', label: () => translate('Monitor'), isVisible: true },
  {
    name: 'qualityProfile',
    label: () => translate('QualityProfile'),
    isVisible: true,
  },
  { name: 'actions', label: () => '', isVisible: true },
];

function MovieImportRootSession() {
  const horizontalScrollerRef = useRef<HTMLDivElement>(null);
  const { rootFolderId: rootFolderIdString } = useParams<{
    rootFolderId?: string;
  }>();
  const rootFolderId = rootFolderIdString
    ? Number(rootFolderIdString)
    : undefined;
  const {
    data: rootFolders,
    isPending: rootsPending,
    error: rootsError,
  } = useMovieRootFolders();
  const {
    data: qualityProfiles,
    isPending: profilesPending,
    error: profilesError,
  } = useMovieQualityProfiles();
  const { data: existingMovies } = useMovies();
  const queryClient = useQueryClient();

  const rootFolder = useMemo(
    () => rootFolders.find((root) => root.id === rootFolderId),
    [rootFolderId, rootFolders]
  );
  const defaultProfileId = useMemo(
    () =>
      (
        qualityProfiles.find((profile) => profile.name === 'Any') ??
        qualityProfiles[0]
      )?.id ?? 0,
    [qualityProfiles]
  );

  const [columnWidths, setColumnWidths] = useState(readColumnWidths);
  const [widthRef, bounds] = useMeasure();
  const fittedColumnWidths = useMemo(
    () => fitLibraryImportColumns(columnWidths, bounds.width),
    [bounds.width, columnWidths]
  );
  useEffect(() => {
    try {
      localStorage.setItem(COLUMN_STORAGE_KEY, JSON.stringify(columnWidths));
    } catch {
      /* private browsing may disable localStorage */
    }
  }, [columnWidths]);
  const resizeColumn = useCallback(
    (name: string, width: number) => {
      setColumnWidths((previous) => ({
        ...previous,
        [name]: Math.min(
          2500,
          Math.max(
            55,
            previous[name] +
              width -
              (fittedColumnWidths[name] ?? previous[name])
          )
        ),
      }));
    },
    [fittedColumnWidths]
  );

  const [includeShortFilms, setIncludeShortFilms] = useState(
    readIncludeShortFilms
  );
  const [selectionMode, setSelectionMode] = useState(readSelectionMode);
  const cachedSession = movieImportSessions.get(rootFolderId ?? 0);
  const [rowStates, setRowStates] = useState<
    Record<string, MovieImportRowState>
  >(() => {
    const rows = cachedSession?.rows ?? {};
    return cachedSession?.includeShortFilms === includeShortFilms
      ? cachedSession.selectionMode === selectionMode
        ? rows
        : applyMovieImportPreference(selectionMode, rows, new Set())
      : resetAutomaticRows(rows);
  });
  const [filter, changeFilter] = useLibraryImportFilter('movie');
  const autoStarted = useRef(false);
  const [searched, setSearched] = useState<Set<string>>(
    () =>
      new Set(
        [...(cachedSession?.searched ?? [])].filter(
          (path) =>
            cachedSession?.includeShortFilms === includeShortFilms ||
            isManualRow(rowStates[path])
        )
      )
  );
  const validCachedRows = useMemo(() => {
    const valid = new Set<string>();

    for (const folder of rootFolder?.unmappedFolders ?? []) {
      if (
        rowStates[folder.path]?.folderEvidence === JSON.stringify([folder.name])
      ) {
        valid.add(folder.path);
      }
    }

    return valid;
  }, [rootFolder, rowStates]);
  const [imported, setImported] = useState<Set<string>>(new Set());
  const [work, setWork] = useState<LookupWork>(idleWork);
  const [isImporting, setIsImporting] = useState(false);
  // Movies-only internal preference; no UI toggle. Strict logic and
  // cached-result reapplication remain implemented for future use.
  const matchingMode: LibraryImportMatchingMode =
    DEFAULT_LIBRARY_IMPORT_MATCHING_MODE;
  const [importError, setImportError] = useState('');
  const [batchMonitored, setBatchMonitored] = useState(true);
  const [batchProfileId, setBatchProfileId] = useState(0);
  const [showMobileBulkOptions, setShowMobileBulkOptions] = useState(false);

  const handleMobileBulkOptionsPress = useCallback(() => {
    setShowMobileBulkOptions((visible) => !visible);
  }, []);

  const getRow = useCallback(
    (path: string): MovieImportRowState =>
      (validCachedRows.has(path) ? rowStates[path] : undefined) ?? {
        selected: false,
        monitored: true,
        qualityProfileId: defaultProfileId,
      },
    [rowStates, defaultProfileId, validCachedRows]
  );

  const updateRow = useCallback(
    (path: string, changes: Partial<MovieImportRowState>) => {
      const folder = rootFolder?.unmappedFolders.find(
        (item) => item.path === path
      );
      if (!folder) return;
      const folderEvidence = JSON.stringify([folder.name]);
      setRowStates((old) => ({
        ...old,
        [path]: {
          ...((old[path]?.folderEvidence === folderEvidence
            ? old[path]
            : undefined) ?? {
            selected: false,
            monitored: true,
            qualityProfileId: defaultProfileId,
          }),
          ...changes,
          folderEvidence,
        },
      }));
    },
    [defaultProfileId, rootFolder]
  );

  const onLookupFinished = useCallback((path: string) => {
    setSearched((old) => new Set(old).add(path));
    setWork((old) => {
      if (!old.active.includes(path)) {
        return old;
      }

      const active = old.active.filter((id) => id !== path);
      const pending = [...old.pending];

      while (active.length < LOOKUP_PARALLELISM && pending.length) {
        active.push(pending.shift()!);
      }

      return { ...old, active, pending, done: old.done + 1 };
    });
  }, []);

  const startProcessing = useCallback(() => {
    const toSearch = (rootFolder?.unmappedFolders ?? [])
      .map((folder) => folder.path)
      .filter(
        (path) =>
          (!searched.has(path) ||
            !validCachedRows.has(path) ||
            rowStates[path]?.savedError) &&
          !imported.has(path)
      );
    setWork({
      active: toSearch.slice(0, LOOKUP_PARALLELISM),
      pending: toSearch.slice(LOOKUP_PARALLELISM),
      done: 0,
      total: toSearch.length,
    });
  }, [rootFolder, searched, imported, validCachedRows, rowStates]);

  useEffect(() => {
    if (
      !autoStarted.current &&
      rootFolder &&
      !rootsPending &&
      !profilesPending
    ) {
      autoStarted.current = true;
      startProcessing();
    }
  }, [rootFolder, rootsPending, profilesPending, startProcessing]);

  useEffect(() => {
    if (rootFolderId) {
      movieImportSessions.set(rootFolderId, {
        rows: rowStates,
        searched,
        includeShortFilms,
        selectionMode,
      });
    }
  }, [rootFolderId, rowStates, searched, includeShortFilms, selectionMode]);

  const cancelProcessing = useCallback(() => {
    setWork(idleWork());
  }, []);

  const changeIncludeShortFilms = useCallback(
    (value: boolean) => {
      if (value === includeShortFilms || isImporting) {
        return;
      }

      const retained = resetAutomaticRows(rowStates);
      setRowStates(retained);
      setSearched(
        (old) => new Set([...old].filter((path) => isManualRow(retained[path])))
      );
      setWork(idleWork());
      autoStarted.current = false;
      setIncludeShortFilms(value);

      try {
        localStorage.setItem(SHORT_FILMS_STORAGE_KEY, String(value));
      } catch {
        // Browser storage is optional.
      }
    },
    [includeShortFilms, isImporting, rowStates]
  );

  const changeImportPreference = useCallback(
    (value: string) => {
      const selection = value === 'selection';

      if (selection === selectionMode || isImporting || work.active.length) {
        return;
      }

      setRowStates((old) =>
        applyMovieImportPreference(selection, old, imported)
      );
      setSelectionMode(selection);

      try {
        localStorage.setItem(
          IMPORT_PREFERENCE_KEY,
          selection ? 'selection' : 'accuracy'
        );
      } catch {
        // Browser preferences are optional.
      }
    },
    [selectionMode, isImporting, work.active.length, imported]
  );

  const existingKeys = useMemo(
    () => new Set(existingMovies.flatMap(getMovieExternalIdentityKeys)),
    [existingMovies]
  );

  const importablePaths = useMemo(
    () =>
      (rootFolder?.unmappedFolders ?? [])
        .map((folder) => folder.path)
        .filter((path) => {
          const state = getRow(path);
          const identity = state.movie && getMovieIdentityKey(state.movie);
          return (
            !!identity &&
            !getMovieExternalIdentityKeys(state.movie!).some((key) =>
              existingKeys.has(key)
            ) &&
            !imported.has(path) &&
            state.qualityProfileId > 0
          );
        }),
    [rootFolder, getRow, existingKeys, imported]
  );

  const selectedPaths = importablePaths.filter((path) => getRow(path).selected);
  const matchedCount = (rootFolder?.unmappedFolders ?? []).filter(
    (folder) => !!getRow(folder.path).movie || imported.has(folder.path)
  ).length;

  const { mutateAsync: importMovie } = useApiMutation<Movie, Movie>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/import',
    method: 'POST',
  });

  const handleImport = useCallback(
    async (paths: string[]) => {
      if (isImporting || work.active.length) {
        return;
      }

      const selected = paths.filter((path) => importablePaths.includes(path));

      if (!selected.length || !rootFolder) {
        return;
      }

      const identities = selected.flatMap((path) =>
        getMovieExternalIdentityKeys(getRow(path).movie!)
      );

      if (new Set(identities).size !== identities.length) {
        setImportError(
          'The same Movie was selected for more than one folder. ' +
            'Resolve duplicate matches before importing.'
        );
        return;
      }

      setImportError('');
      setIsImporting(true);

      try {
        for (const path of selected) {
          const state = getRow(path);
          await importMovie({
            ...state.movie!,
            monitored: state.monitored,
            path,
            rootFolderId: rootFolder.id,
            rootFolderPath: rootFolder.path,
            qualityProfileId: state.qualityProfileId,
          });
          setImported((current) => new Set(current).add(path));
          updateRow(path, { selected: false });
        }
      } catch (error) {
        setImportError(
          error instanceof Error
            ? error.message
            : 'Movie import failed. Remaining movies were not imported.'
        );
      } finally {
        setIsImporting(false);
        await queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie'),
        });
        await queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie/rootfolder'),
        });
      }
    },
    [
      getRow,
      importMovie,
      importablePaths,
      isImporting,
      queryClient,
      rootFolder,
      updateRow,
      work.active.length,
    ]
  );

  const selectAll = useCallback(
    (value: boolean) => {
      importablePaths.forEach((path) =>
        updateRow(path, { selected: value, checkedOverride: value })
      );
    },
    [importablePaths, updateRow]
  );

  const changeBulkMonitoring = useCallback(
    (value: boolean) => {
      setBatchMonitored(value);
      selectedPaths.forEach((path) => updateRow(path, { monitored: value }));
    },
    [selectedPaths, updateRow]
  );

  const changeBulkProfile = useCallback(
    (value: number) => {
      setBatchProfileId(value);
      selectedPaths.forEach((path) =>
        updateRow(path, { qualityProfileId: value })
      );
    },
    [selectedPaths, updateRow]
  );

  const profileOptions = useMemo<SelectInputOption[]>(
    () =>
      qualityProfiles.map(({ id, name }) => ({ key: String(id), value: name })),
    [qualityProfiles]
  );

  if (rootsPending || profilesPending) {
    return (
      <PageContent title={translate('MovieLibraryImport')}>
        <PageContentBody>
          <LoadingIndicator />
        </PageContentBody>
      </PageContent>
    );
  }

  const folders = rootFolder?.unmappedFolders ?? [];
  const isProcessing = work.active.length > 0;
  const needsLookup = folders.some(
    (folder) =>
      (!searched.has(folder.path) ||
        !validCachedRows.has(folder.path) ||
        rowStates[folder.path]?.savedError) &&
      !imported.has(folder.path)
  );
  const searchedCount = folders.filter(
    (folder) => searched.has(folder.path) && validCachedRows.has(folder.path)
  ).length;
  const columns: Column[] = importColumns.map((column) =>
    column.name === 'select'
      ? {
          ...column,
          label: (
            <CheckInput
              name="selectAllMovieImports"
              ariaLabel="Select all matched movies"
              value={
                !!importablePaths.length &&
                selectedPaths.length === importablePaths.length
              }
              isDisabled={!importablePaths.length || isImporting}
              onChange={({ value }) => selectAll(Boolean(value))}
            />
          ),
        }
      : column
  );

  return (
    <PageContent title={translate('MovieLibraryImport')}>
      <PageContentBody>
        {rootsError ? (
          <Alert kind={kinds.DANGER}>{getErrorMessage(rootsError)}</Alert>
        ) : null}
        {profilesError ? (
          <Alert kind={kinds.DANGER}>{getErrorMessage(profilesError)}</Alert>
        ) : null}
        {!rootFolderId ? (
          <Alert kind={kinds.INFO}>
            Select a Movies root folder to review and import its existing films.
          </Alert>
        ) : !rootFolder ? (
          <Alert kind={kinds.DANGER}>
            {translate('MovieRootFolderNotFound')}
          </Alert>
        ) : folders.length ? (
          <>
            <div
              className={importControlsStyles.topControls}
              role="region"
              aria-label="Movies library import controls"
            >
              <button
                type="button"
                className={`${importControlsStyles.bulkToggle} ${
                  showMobileBulkOptions
                    ? importControlsStyles.bulkToggleOpen
                    : ''
                }`}
                aria-expanded={showMobileBulkOptions}
                aria-controls="movie-import-bulk-options"
                onClick={handleMobileBulkOptionsPress}
              >
                Bulk options
              </button>
              <div
                id="movie-import-bulk-options"
                className={`${importControlsStyles.bulkControls} ${
                  showMobileBulkOptions
                    ? ''
                    : importControlsStyles.bulkControlsCollapsed
                }`}
              >
                <div className={importControlsStyles.bulkField}>
                  <div className={importControlsStyles.label}>
                    {translate('Monitor')}
                  </div>
                  <CheckInput
                    name="bulkMovieMonitored"
                    value={batchMonitored}
                    isDisabled={!selectedPaths.length || isImporting}
                    onChange={({ value }) =>
                      changeBulkMonitoring(Boolean(value))
                    }
                  />
                </div>
                <div className={importControlsStyles.bulkField}>
                  <div className={importControlsStyles.label}>
                    {translate('QualityProfile')}
                  </div>
                  <SelectInput<string>
                    name="bulkMovieQualityProfile"
                    value={String(batchProfileId || defaultProfileId)}
                    values={profileOptions}
                    isDisabled={!selectedPaths.length || isImporting}
                    onChange={({ value }) => changeBulkProfile(Number(value))}
                  />
                </div>
              </div>
              <div className={importControlsStyles.bulkField}>
                <div className={importControlsStyles.label}>
                  Include short films
                </div>
                <CheckInput
                  name="includeShortFilms"
                  ariaLabel="Include short films"
                  value={includeShortFilms}
                  isDisabled={isImporting}
                  onChange={({ value }) =>
                    changeIncludeShortFilms(Boolean(value))
                  }
                />
              </div>
              <div className={importControlsStyles.bulkField}>
                <div className={importControlsStyles.label}>Matching</div>
                <SelectInput<string>
                  name="movieImportPreference"
                  value={selectionMode ? 'selection' : 'accuracy'}
                  values={[
                    { key: 'accuracy', value: 'Accuracy' },
                    { key: 'selection', value: 'Selection' },
                  ]}
                  isDisabled={isImporting || isProcessing}
                  onChange={({ value }) => changeImportPreference(value)}
                />
              </div>
              <LibraryImportShow filter={filter} onChange={changeFilter} />
              <div className={importControlsStyles.actions}>
                <Button
                  kind={kinds.PRIMARY}
                  isDisabled={
                    !selectedPaths.length || isProcessing || isImporting
                  }
                  onPress={() => handleImport(selectedPaths)}
                >
                  Import {selectedPaths.length} Movies
                </Button>
                {isProcessing ? (
                  <Button kind={kinds.WARNING} onPress={cancelProcessing}>
                    {translate('CancelProcessing')}
                  </Button>
                ) : needsLookup ? (
                  <Button kind={kinds.SUCCESS} onPress={startProcessing}>
                    {translate('StartProcessing')}
                  </Button>
                ) : null}
                {isProcessing ? (
                  <span className={importControlsStyles.processingStatus}>
                    <LoadingIndicator size={20} /> Processing Folders:{' '}
                    {work.done} / {work.total}
                  </span>
                ) : null}
              </div>
            </div>
            {importError ? (
              <Alert kind={kinds.DANGER}>{importError}</Alert>
            ) : null}
            <LibraryImportSummary
              total={folders.length}
              matched={matchedCount}
              searched={searchedCount}
              selected={selectedPaths.length}
            />
            <p className={importControlsStyles.helperNote}>
              {selectionMode
                ? 'Selection preselects eligible unverified choices, including corroborated single matches from capped searches. Conflicts, invalid evidence and failed searches remain unselected. '
                : 'Accuracy preserves the existing verified and suggested matches. '}
              Only known features (40+ minutes) are preselected when short films
              are excluded. Short films remain manually selectable. Review all
              suggestions before importing. No best guess automatically
              authorizes a Movie import. Up to three lookups run concurrently.
            </p>
            <div ref={widthRef} className={styles.tableWidth}>
              <SyncedHorizontalScrollbar
                targetRef={horizontalScrollerRef}
                resizeKey={Object.values(fittedColumnWidths).join(',')}
              />
              <Table
                className={styles.movieTable}
                columns={columns}
                horizontalScrollerRef={horizontalScrollerRef}
                columnWidths={fittedColumnWidths}
                onColumnResize={resizeColumn}
              >
                <TableBody>
                  {folders.map((folder) => (
                    <MovieLibraryImportRow
                      key={JSON.stringify([
                        folder.path,
                        folder.name,
                        includeShortFilms,
                      ])}
                      folder={folder}
                      hidden={
                        !matchesLibraryImportFilter(filter, {
                          processed:
                            searched.has(folder.path) &&
                            validCachedRows.has(folder.path),
                          matched: !!getRow(folder.path).movie,
                          suggested: Boolean(
                            matchingMode === 'all' &&
                              !getRow(folder.path).manualChoice &&
                              !getRow(folder.path).savedError &&
                              !imported.has(folder.path) &&
                              isPermissiveMatchUnverified(
                                getRow(folder.path).movie,
                                getRow(folder.path).strictMovie,
                                getMovieIdentityKey
                              ) &&
                              !getMovieExternalIdentityKeys(
                                getRow(folder.path).movie!
                              ).some((key) => existingKeys.has(key))
                          ),
                          review:
                            !imported.has(folder.path) &&
                            isMovieImportReviewRow(getRow(folder.path)),
                          selected: selectedPaths.includes(folder.path),
                        })
                      }
                      qualityProfiles={qualityProfiles}
                      state={getRow(folder.path)}
                      matchingMode={matchingMode}
                      selectionMode={selectionMode}
                      existingKeys={existingKeys}
                      discoveryDisabled={isProcessing}
                      includeShortFilms={includeShortFilms}
                      processing={work.active.includes(folder.path)}
                      imported={imported.has(folder.path)}
                      isImporting={isImporting}
                      onChange={updateRow}
                      onLookupFinished={onLookupFinished}
                      onImport={handleImport}
                    />
                  ))}
                </TableBody>
              </Table>
            </div>
          </>
        ) : (
          <Alert kind={kinds.INFO}>
            {translate('AllMoviesInRootFolderHaveBeenImported', {
              path: rootFolder.path,
            })}
          </Alert>
        )}
      </PageContentBody>
    </PageContent>
  );
}

// Browser-session-only cache. A root change remounts the importer so no
// active work or selections can leak between independent root folders.
const movieImportSessions = new Map<
  number,
  {
    rows: Record<string, MovieImportRowState>;
    searched: Set<string>;
    includeShortFilms: boolean;
    selectionMode: boolean;
  }
>();

export default function MovieImportRoot() {
  const { rootFolderId } = useParams<{ rootFolderId?: string }>();
  return <MovieImportRootSession key={rootFolderId ?? ''} />;
}
