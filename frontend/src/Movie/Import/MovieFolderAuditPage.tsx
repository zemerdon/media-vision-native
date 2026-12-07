/* eslint-disable react/jsx-no-bind -- explicit per-row review controls. */
import { useQueryClient } from '@tanstack/react-query';
import React, { useEffect, useRef, useState } from 'react';
import Alert from 'Components/Alert';
import 'Components/NeonAction.css';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarBackButton from 'Components/Page/Toolbar/PageToolbarBackButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { kinds } from 'Helpers/Props';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import fetchJson, { ApiError, urlBase } from 'Utilities/Fetch/fetchJson';
import styles from './MovieFolderAuditPage.css';

interface Root {
  id: number;
  path: string;
}
interface AuditFile {
  name: string;
  title: string;
  year?: number;
}
interface AuditRow {
  folder: string;
  status: string;
  reason: string;
  files: AuditFile[];
  suggestedFolder?: string;
  token?: string;
  importedMovieId?: number;
  importedMovieTitle?: string;
}
interface Scan {
  scanned: number;
  matched: number;
  protected: number;
  rows: AuditRow[];
}

interface RenameProgress {
  completed: number;
  total: number;
  currentFolder?: string;
  destination?: string;
  status: 'renaming' | 'renamed' | 'stopped' | 'complete';
  message?: string;
}

const issueOptions = [
  { key: 'all', label: 'All issues' },
  { key: 'title', label: 'Title differs' },
  { key: 'year', label: 'Release year differs' },
  { key: 'both', label: 'Title and year differ' },
  { key: 'unknownYear', label: 'No clear release year' },
  { key: 'review', label: 'Other manual review' },
] as const;

function issueKey(row: AuditRow) {
  if (row.reason.startsWith('Title and year differ.')) {
    return 'both';
  }

  if (row.reason.startsWith('Title differs.')) {
    return 'title';
  }

  if (row.reason.startsWith('Release year differs.')) {
    return 'year';
  }

  if (row.reason.includes('no clear release year')) {
    return 'unknownYear';
  }

  return 'review';
}

const path = '/movie/folder-audit';
const endpoint = urlBase + MOVIE_API_ROOT + path;
const headers = () => ({ 'X-Api-Key': window.MediaVision.apiKey });
const errorText = (error: unknown) =>
  error instanceof ApiError
    ? error.statusBody?.message || 'Request failed. Scan again.'
    : 'Request failed. Scan again.';

function MovieFolderAuditPage() {
  const roots = useApiQuery<Root[]>({
    apiRoot: MOVIE_API_ROOT,
    path: `${path}/roots`,
  });
  const queryClient = useQueryClient();
  const [rootId, setRootId] = useState(0);
  const [results, setResults] = useState<Record<number, Scan>>({});
  const [allRoots, setAllRoots] = useState<Root[]>([]);
  const [scanProgress, setScanProgress] = useState<{ completed: number; total: number; path: string }>();
  const [scanFailures, setScanFailures] = useState<string[]>([]);
  const scanLock = useRef(false);
  const result = results[rootId];
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState('');
  const [failed, setFailed] = useState(false);
  const [filter, setFilter] = useState('');
  const [issue, setIssue] = useState('all');
  const [mismatchesOnly, setMismatchesOnly] = useState(true);
  const [limit, setLimit] = useState(50);
  const [pending, setPending] = useState<AuditRow>();
  const [pendingBatch, setPendingBatch] = useState<AuditRow[]>();
  const [selectedFolders, setSelectedFolders] = useState<string[]>([]);
  const renameLock = useRef(false);
  const [renameProgress, setRenameProgress] = useState<RenameProgress>();
  const [renameStarted, setRenameStarted] = useState<number>();
  const [elapsedSeconds, setElapsedSeconds] = useState(0);

  useEffect(() => {
    if (renameStarted == null) {
      return;
    }

    const timer = setInterval(() => {
      setElapsedSeconds(Math.floor((Date.now() - renameStarted) / 1000));
    }, 1000);

    return () => clearInterval(timer);
  }, [renameStarted]);

  useEffect(() => {
    if (!rootId && roots.data?.length) {
      setRootId(roots.data[0].id);
    }
  }, [rootId, roots.data]);

  function selectRoot(id: number) {
    setRootId(id);
    setSelectedFolders([]);
    setPending(undefined);
    setPendingBatch(undefined);
    setLimit(50);
  }

  async function scan(scanAll = false) {
    const targets = (roots.data ?? []).filter((root) => scanAll || root.id === rootId);
    if (!targets.length || busy || scanLock.current || renameLock.current) {
      return;
    }

    scanLock.current = true;
    setBusy(true);
    setFailed(false);
    setMessage('');
    setResults({});
    setAllRoots(scanAll ? targets : []);
    setScanFailures([]);
    setSelectedFolders([]);
    setPending(undefined);
    setPendingBatch(undefined);
    setLimit(50);

    const completed: Record<number, Scan> = {};
    const failures: string[] = [];

    try {
      for (const [index, root] of targets.entries()) {
        setScanProgress({ completed: index, total: targets.length, path: root.path });
        try {
          completed[root.id] = await fetchJson<Scan, void>({
            path: `${endpoint}?rootId=${root.id}`,
            headers: headers(),
          });
          setResults({ ...completed });
        } catch (error) {
          failures.push(`${root.path}: ${errorText(error)}`);
          setScanFailures([...failures]);
        }
      }

      if (scanAll && !completed[rootId]) {
        const first = targets.find((root) => completed[root.id]);
        if (first) {
          selectRoot(first.id);
        }
      }

      if (failures.length) {
        setFailed(true);
        setMessage(`Scanned ${targets.length - failures.length} of ${targets.length} roots. ${failures.length} failed; successful results are retained.`);
      }
    } finally {
      scanLock.current = false;
      setScanProgress(undefined);
      setBusy(false);
    }
  }

  async function rename(row: AuditRow | AuditRow[]) {
    const batch = Array.isArray(row) ? row : [row];

    if (
      busy ||
      renameLock.current ||
      scanLock.current ||
      !roots.data?.some((root) => root.id === rootId) ||
      !batch.length ||
      batch.some((item) => !item.token || !item.suggestedFolder)
    ) {
      return;
    }

    renameLock.current = true;
    setBusy(true);
    setFailed(false);
    setMessage('');
    // Freeze the approved rows. One request shares the root inventory;
    // the server still revalidates and commits each rename separately.
    setResults((current) => {
      const next = { ...current };
      delete next[rootId];
      return next;
    });
    setSelectedFolders([]);
    setRenameProgress({ completed: 0, total: batch.length, status: 'renaming' });
    setRenameStarted(Date.now());
    setElapsedSeconds(0);
    let completed = 0;
    let lastFolder = '';
    let currentFolder = batch[0].folder;
    let terminal = false;

    try {
      const response = await fetch(`${endpoint}/rename-batch`, {
        method: 'POST',
        headers: { ...headers(), 'Content-Type': 'application/json' },
        body: JSON.stringify({
          rootId,
          items: batch.map((item) => ({ folder: item.folder, token: item.token })),
        }),
      });
      if (!response.ok) {
        const body = await response.json().catch(() => undefined);
        throw new Error(body?.message || 'Could not start folder renaming.');
      }

      if (!response.body) {
        throw new Error('Rename progress stream unavailable.');
      }

      const reader = response.body.getReader();
      const decoder = new TextDecoder();
      let buffered = '';
      const receive = (line: string) => {
        if (!line.trim()) {
          return;
        }

        const event = JSON.parse(line) as RenameProgress;
        if (
          terminal ||
          event.total !== batch.length ||
          !Number.isInteger(event.completed) ||
          event.completed < completed ||
          event.completed > batch.length ||
          !['renaming', 'renamed', 'stopped', 'complete'].includes(event.status)
        ) {
          throw new Error('Rename progress could not be verified.');
        }

        completed = event.completed;
        currentFolder = event.currentFolder ?? currentFolder;
        lastFolder = event.destination ?? lastFolder;
        setRenameProgress(event);
        if (event.status === 'stopped') {
          terminal = true;
          setFailed(true);
          setMessage(
            `Confirmed ${completed} of ${batch.length} renames. Stopped at ${currentFolder}. ${event.message ?? 'Scan again.'}`
          );
        } else if (event.status === 'complete') {
          if (completed !== batch.length) {
            throw new Error('Incomplete rename confirmation.');
          }

          terminal = true;
          setMessage(
            batch.length === 1
              ? `Renamed folder to ${lastFolder}.`
              : `Renamed ${completed} folders.`
          );
        }
      };

      try {
        for (;;) {
          const { value, done } = await reader.read();
          buffered += decoder.decode(value, { stream: !done });
          const lines = buffered.split('\n');
          buffered = lines.pop() ?? '';
          lines.forEach(receive);
          if (done) {
            if (buffered.trim()) {
              throw new Error('Incomplete rename response.');
            }

            break;
          }
        }
      } finally {
        await reader.cancel().catch(() => undefined);
        reader.releaseLock();
      }

      if (!terminal) {
        throw new Error('Rename confirmation was interrupted.');
      }
    } catch (error) {
      setFailed(true);
      setMessage(
        `Confirmed ${completed} of ${batch.length} renames. Last folder: ${currentFolder}. ${error instanceof Error ? error.message : 'Request failed.'} Check the rescan before retrying.`
      );
    }

    try {
      await queryClient.invalidateQueries({
        queryKey: movieApiQueryKey('/movie/rootfolder'),
      });
      await queryClient.invalidateQueries({
        queryKey: movieApiQueryKey('/movie'),
      });
      await queryClient.invalidateQueries({
        queryKey: movieApiQueryKey('/moviefile'),
      });
      const refreshed = await fetchJson<Scan, void>({
        path: `${endpoint}?rootId=${rootId}`,
        headers: headers(),
      });
      setResults((current) => ({ ...current, [rootId]: refreshed }));
    } catch {
      setFailed(true);
      setMessage(
        `Confirmed ${completed} of ${batch.length} renames. Rescan failed. Check the folder state before trying again.`
      );
    } finally {
      renameLock.current = false;
      setRenameStarted(undefined);
      setRenameProgress(undefined);
      setBusy(false);
    }
  }

  const term = filter.trim().toLocaleLowerCase();
  const rows = (result?.rows ?? []).filter(
    (row) =>
      (!mismatchesOnly || !!row.token) &&
      (issue === 'all' || issueKey(row) === issue) &&
      (!term ||
        [row.folder, row.suggestedFolder ?? '', ...row.files.map((f) => f.name)]
          .join(' ')
          .toLocaleLowerCase()
          .includes(term))
  );
  const mismatches = (result?.rows ?? []).filter((row) => !!row.token).length;
  const eligibleRows = rows.filter((row) => row.token && row.suggestedFolder);
  const selectedRows = eligibleRows.filter((row) =>
    selectedFolders.includes(row.folder)
  );
  const allSelected =
    eligibleRows.length > 0 && selectedRows.length === eligibleRows.length;

  return (
    <PageContent title="Folder / Filename Audit">
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarBackButton fallback="/movies/import" isDisabled={busy} />
        </PageToolbarSection>
      </PageToolbar>
      <PageContentBody>
        <div className={styles.heading}>
          <div>
            <h2 data-mv-heading="page">Organise your Movie library</h2>
            <Alert kind={kinds.INFO}>
              <strong>What does Folder / Filename Audit do?</strong>
              <p>
              Compare folder names with direct video filenames, before or after
              importing. Filename evidence is advisory, not verified movie
              identity. Scan is read-only. A filename correction does not
              guarantee a better metadata match. Review and select corrections
              before renaming; no individual files or Movie identities are
              changed. Imported Movie paths are updated.
              </p>
            </Alert>
          </div>
        </div>
        {roots.isFetching && !roots.data ? <LoadingIndicator /> : null}
        {roots.error ? (
          <Alert kind={kinds.DANGER}>Could not load Movie root folders.</Alert>
        ) : null}
        {roots.data?.length === 0 ? (
          <Alert kind={kinds.WARNING}>
            Add a Movie root folder in Library Import first.
          </Alert>
        ) : null}
        <div className={styles.controls}>
          <label>
            Movie root folder
            <select
              value={rootId}
              disabled={busy}
              onChange={(event) => {
                selectRoot(Number(event.target.value));
                setMessage('');
              }}
            >
              {(roots.data ?? []).map((root) => (
                <option key={root.id} value={root.id}>
                  {root.path}
                </option>
              ))}
            </select>
          </label>
          <button className="mv-neon-action" type="button" disabled={!rootId || busy} onClick={() => scan()}>
            {busy ? 'Working…' : 'Scan folders'}
          </button>
          <button className="mv-neon-action" type="button" disabled={!roots.data?.length || busy} onClick={() => scan(true)}>
            Scan all folders
          </button>
          <label>
            Search results
            <input
              value={filter}
              disabled={busy}
              onChange={(event) => {
                setFilter(event.target.value);
                setSelectedFolders([]);
                setLimit(50);
              }}
            />
          </label>
          <label>
            Issue type
            <select
              value={issue}
              disabled={busy}
              onChange={(event) => {
                setIssue(event.target.value);
                setSelectedFolders([]);
                setLimit(50);
              }}
            >
              {issueOptions.map(({ key, label }) => (
                <option key={key} value={key}>
                  {label}
                  {result
                    ? ` (${
                        result.rows.filter(
                          (row) => key === 'all' || issueKey(row) === key
                        ).length
                      })`
                    : ''}
                </option>
              ))}
            </select>
          </label>
          <label className={styles.linkedToggle}>
            <input
              type="checkbox"
              checked={mismatchesOnly}
              disabled={busy}
              onChange={(event) => {
                setMismatchesOnly(event.target.checked);
                setSelectedFolders([]);
                setLimit(50);
              }}
            />
            Suggested corrections only
          </label>
        </div>
        {message ? (
          <Alert kind={failed ? kinds.DANGER : kinds.SUCCESS}>{message}</Alert>
        ) : null}
        {scanFailures.length ? (
          <Alert kind={kinds.WARNING}>
            {scanFailures.map((failure) => <div key={failure}>{failure}</div>)}
          </Alert>
        ) : null}
        {scanProgress ? (
          <div className={styles.renameProgress} role="status" aria-live="polite">
            <strong>{scanProgress.completed} / {scanProgress.total} roots processed</strong>
            <progress value={scanProgress.completed} max={scanProgress.total} />
            <div>Scanning: {scanProgress.path}</div>
          </div>
        ) : null}
        {allRoots.length ? (
          <div className={styles.rootSummary}>
            <strong>All Movie roots — {allRoots.filter((root) => results[root.id]).length} / {allRoots.length} scanned</strong>
            <div>
              Scanned: {Object.values(results).reduce((sum, scan) => sum + scan.scanned, 0)}
              {' · '}Matched: {Object.values(results).reduce((sum, scan) => sum + scan.matched, 0)}
              {' · '}Suggested corrections: {Object.values(results).reduce((sum, scan) => sum + scan.rows.filter((row) => row.token).length, 0)}
            </div>
            <div>Select a root to review its saved results. Corrections apply only to that root.</div>
            {allRoots.map((root) => (
              <button
                key={root.id}
                className="mv-neon-action"
                type="button"
                disabled={busy || !roots.data?.some((current) => current.id === root.id)}
                aria-pressed={root.id === rootId}
                onClick={() => selectRoot(root.id)}
              >
                {root.path} — {results[root.id] ? results[root.id].rows.filter((row) => row.token).length + ' corrections' : 'Not scanned'}
              </button>
            ))}
          </div>
        ) : null}
        {renameProgress ? (
          <div className={styles.renameProgress} role="status" aria-live="polite">
            <div>
              <strong>
                {renameProgress.completed} / {renameProgress.total} folders renamed
              </strong>
              {' · '}{Math.floor(elapsedSeconds / 60)}m {elapsedSeconds % 60}s
            </div>
            <progress value={renameProgress.completed} max={renameProgress.total} />
            <div>
              {renameProgress.status === 'complete' || renameProgress.status === 'stopped'
                ? 'Checking the folder state…'
                : renameProgress.currentFolder
                ? `Processing: ${renameProgress.currentFolder}`
                : 'Preparing confirmed corrections…'}
            </div>
          </div>
        ) : busy && !scanProgress ? <LoadingIndicator /> : null}
        {result ? (
          <>
            <div className={styles.summary} role="status">
              Scanned: <strong>{result.scanned}</strong>
              {' · '}Matched: <strong>{result.matched}</strong>
              {' · '}Suggested corrections: <strong>{mismatches}</strong>
              {' · '}Manual review:{' '}
              <strong>
                {result.rows.length - mismatches - result.protected}
              </strong>
              {' · '}Protected: <strong>{result.protected}</strong>
            </div>
            {eligibleRows.length ? (
              <div className={styles.bulk}>
                <label>
                  <input
                    type="checkbox"
                    checked={allSelected}
                    disabled={busy}
                    onChange={(event) =>
                      setSelectedFolders(
                        event.target.checked
                          ? eligibleRows.map((row) => row.folder)
                          : []
                      )
                    }
                  />
                  Select all {eligibleRows.length} eligible corrections
                </label>
                <button
                  className="mv-neon-action"
                  type="button"
                  disabled={busy || !selectedRows.length}
                  onClick={() => setPendingBatch(selectedRows)}
                >
                  {allSelected ? 'Rename all' : 'Rename selected'} (
                  {selectedRows.length})
                </button>
              </div>
            ) : null}
            {rows.length ? (
              <div className={styles.scroll}>
                <div className={styles.table}>
                  <div className={styles.tableHeader}>
                    <span>Folder</span>
                    <span>Video filename(s)</span>
                    <span>Review / suggested folder</span>
                    <span>Action</span>
                  </div>
                  {rows.slice(0, limit).map((row) => (
                    <div key={row.folder} className={styles.tableRow}>
                      <div className={styles.folder}>
                        {row.token && row.suggestedFolder ? (
                          <label className={styles.folderChoice}>
                            <input
                              type="checkbox"
                              aria-label={`Select correction for ${row.folder}`}
                              checked={selectedFolders.includes(row.folder)}
                              disabled={busy}
                              onChange={(event) =>
                                setSelectedFolders((current) =>
                                  event.target.checked
                                    ? [...current, row.folder]
                                    : current.filter(
                                        (folder) => folder !== row.folder
                                      )
                                )
                              }
                            />
                            <strong>{row.folder}</strong>
                          </label>
                        ) : (
                          <strong>{row.folder}</strong>
                        )}
                      </div>
                      <div className={styles.files}>
                        {row.files.length
                          ? row.files.map((file) => (
                              <div key={file.name}>{file.name}</div>
                            ))
                          : 'No direct video evidence'}
                      </div>
                      <div className={styles.review}>
                        <div>{row.reason}</div>
                        {row.importedMovieId ? (
                          <div>
                            Imported Movie: {row.importedMovieTitle} — path will
                            be updated.
                          </div>
                        ) : null}
                        {row.suggestedFolder ? (
                          <strong>{row.suggestedFolder}</strong>
                        ) : null}
                      </div>
                      <div className={styles.actions}>
                        {row.token ? (
                          <button
                            className="mv-neon-action"
                            type="button"
                            disabled={busy}
                            onClick={() => setPending(row)}
                          >
                            Rename folder
                          </button>
                        ) : (
                          <span>
                            {row.status === 'protected'
                              ? 'Protected'
                              : 'Manual review'}
                          </span>
                        )}
                      </div>
                    </div>
                  ))}
                </div>
              </div>
            ) : (
              <p>No matching issues to display.</p>
            )}
            {rows.length > limit ? (
              <button className="mv-neon-action" type="button" onClick={() => setLimit(limit + 50)}>
                Show more ({rows.length - limit} remaining)
              </button>
            ) : null}
          </>
        ) : null}
        <ConfirmModal
          isOpen={!!pending || !!pendingBatch}
          title={
            pendingBatch
              ? `Rename ${pendingBatch.length} Movie folders?`
              : 'Rename this Movie folder?'
          }
          message={
            <div className={styles.confirm}>
              {pendingBatch ? (
                <div className={styles.batchList}>
                  {pendingBatch.map((row) => (
                    <p key={row.folder}>
                      {row.folder} → {row.suggestedFolder}
                    </p>
                  ))}
                </div>
              ) : (
                <>
                  <p>{pending?.folder}</p>
                  <p>→ {pending?.suggestedFolder}</p>
                </>
              )}
              {pendingBatch ? (
                <p>
                  Only these selected corrections in the current root will be
                  attempted, including rows beyond the visible page. Renames
                  stop at the first failure. Completed renames are not undone.
                </p>
              ) : null}
              <p>
                Confirm the filename identifies the intended movie. All files
                and subtitles stay inside the folder. Existing Movie paths are
                updated; IDs, metadata, monitoring and relative file links stay
                unchanged. Do not rename while importing or moving these Movies.
                The root must be writable. A filename-based name is not a
                verified metadata identity.
              </p>
            </div>
          }
          confirmLabel="Confirm rename"
          kind={kinds.WARNING}
          onCancel={() => {
            setPending(undefined);
            setPendingBatch(undefined);
          }}
          onConfirm={async () => {
            const row = pendingBatch ?? pending;
            setPending(undefined);
            setPendingBatch(undefined);

            if (row) {
              await rename(row);
            }
          }}
        />
      </PageContentBody>
    </PageContent>
  );
}

export default MovieFolderAuditPage;
