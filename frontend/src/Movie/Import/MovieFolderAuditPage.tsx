/* eslint-disable react/jsx-no-bind -- explicit per-row review controls. */
import { useQueryClient } from '@tanstack/react-query';
import React, { useEffect, useRef, useState } from 'react';
import Alert from 'Components/Alert';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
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
  const [result, setResult] = useState<Scan>();
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState('');
  const [failed, setFailed] = useState(false);
  const [filter, setFilter] = useState('');
  const [issue, setIssue] = useState('all');
  const [mismatchesOnly, setMismatchesOnly] = useState(false);
  const [limit, setLimit] = useState(50);
  const [pending, setPending] = useState<AuditRow>();
  const [pendingBatch, setPendingBatch] = useState<AuditRow[]>();
  const [selectedFolders, setSelectedFolders] = useState<string[]>([]);
  const renameLock = useRef(false);

  useEffect(() => {
    if (!rootId && roots.data?.length) {
      setRootId(roots.data[0].id);
    }
  }, [rootId, roots.data]);

  async function scan() {
    if (!rootId || busy) {
      return;
    }

    setBusy(true);
    setFailed(false);
    setMessage('');
    setResult(undefined);
    setSelectedFolders([]);
    setLimit(50);

    try {
      setResult(
        await fetchJson<Scan, void>({
          path: `${endpoint}?rootId=${rootId}`,
          headers: headers(),
        })
      );
    } catch (error) {
      setMessage(errorText(error));
      setFailed(true);
    } finally {
      setBusy(false);
    }
  }

  async function rename(row: AuditRow | AuditRow[]) {
    const batch = Array.isArray(row) ? row : [row];

    if (
      busy ||
      renameLock.current ||
      !rootId ||
      !batch.length ||
      batch.some((item) => !item.token || !item.suggestedFolder)
    ) {
      return;
    }

    renameLock.current = true;
    setBusy(true);
    setFailed(false);
    setMessage('');
    // Freeze the explicitly approved batch. Use the existing guarded API
    // for every folder, stopping at the first failure or uncertain response.
    setResult(undefined);
    setSelectedFolders([]);
    let completed = 0;
    let lastFolder = '';

    for (const item of batch) {
      try {
        const renamed = await fetchJson<
          { folder: string },
          { rootId: number; folder: string; token: string }
        >({
          path: `${endpoint}/rename`,
          method: 'POST',
          headers: headers(),
          body: { rootId, folder: item.folder, token: item.token! },
        });
        completed++;
        lastFolder = renamed.folder;
      } catch (error) {
        setFailed(true);
        setMessage(
          `Confirmed ${completed} of ${batch.length} renames. Stopped at ${
            item.folder
          }. ${errorText(error)} Check the rescan before retrying.`
        );
        break;
      }
    }

    if (completed === batch.length) {
      setMessage(
        batch.length === 1
          ? `Renamed folder to ${lastFolder}.`
          : `Renamed ${completed} folders.`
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
      setResult(
        await fetchJson<Scan, void>({
          path: `${endpoint}?rootId=${rootId}`,
          headers: headers(),
        })
      );
    } catch {
      setFailed(true);
      setMessage(
        `Confirmed ${completed} of ${batch.length} renames. Rescan failed. Check the folder state before trying again.`
      );
    } finally {
      renameLock.current = false;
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
      <PageContentBody>
        <div className={styles.heading}>
          <div>
            <h2>Organise your Movie library</h2>
            <p>
              Compare folder names with direct video filenames, before or after
              importing. Filename evidence is advisory, not verified movie
              identity. Scan is read-only. A filename correction does not
              guarantee a better metadata match. Review and select corrections
              before renaming; no individual files or Movie identities are
              changed. Imported Movie paths are updated.
            </p>
          </div>
          <Button to="/movies/import" isDisabled={busy}>
            Back to Library Import
          </Button>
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
                setRootId(Number(event.target.value));
                setResult(undefined);
                setSelectedFolders([]);
                setMessage('');
                setLimit(50);
              }}
            >
              {(roots.data ?? []).map((root) => (
                <option key={root.id} value={root.id}>
                  {root.path}
                </option>
              ))}
            </select>
          </label>
          <button type="button" disabled={!rootId || busy} onClick={scan}>
            {busy ? 'Working…' : 'Scan folders'}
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
        {busy ? <LoadingIndicator /> : null}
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
              <button type="button" onClick={() => setLimit(limit + 50)}>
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
