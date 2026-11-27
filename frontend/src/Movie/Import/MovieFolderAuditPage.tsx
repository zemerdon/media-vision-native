/* eslint-disable react/jsx-no-bind -- explicit per-row review controls. */
import { useQueryClient } from '@tanstack/react-query';
import React, { useEffect, useState } from 'react';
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
}
interface Scan {
  scanned: number;
  matched: number;
  protected: number;
  rows: AuditRow[];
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
  const [mismatchesOnly, setMismatchesOnly] = useState(false);
  const [limit, setLimit] = useState(50);
  const [pending, setPending] = useState<AuditRow>();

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

  async function rename(row: AuditRow) {
    if (busy || !row.token || !row.suggestedFolder || !rootId) {
      return;
    }

    setBusy(true);
    setFailed(false);
    setMessage('');
    // Never leave stale rename buttons active after a mutation, even when
    // the response is interrupted. Re-read the actual disk state.
    setResult(undefined);

    try {
      const renamed = await fetchJson<
        { folder: string },
        { rootId: number; folder: string; token: string }
      >({
        path: `${endpoint}/rename`,
        method: 'POST',
        headers: headers(),
        body: { rootId, folder: row.folder, token: row.token },
      });
      setMessage(`Renamed folder to ${renamed.folder}.`);
    } catch (error) {
      setMessage(errorText(error));
      setFailed(true);
    }

    try {
      await queryClient.invalidateQueries({
        queryKey: movieApiQueryKey('/movie/rootfolder'),
      });
      setResult(
        await fetchJson<Scan, void>({
          path: `${endpoint}?rootId=${rootId}`,
          headers: headers(),
        })
      );
    } catch {
      setFailed(true);
      setMessage('Rescan failed. Check the folder state before trying again.');
    } finally {
      setBusy(false);
    }
  }

  const term = filter.trim().toLocaleLowerCase();
  const rows = (result?.rows ?? []).filter(
    (row) =>
      (!mismatchesOnly || !!row.token) &&
      (!term ||
        [row.folder, row.suggestedFolder ?? '', ...row.files.map((f) => f.name)]
          .join(' ')
          .toLocaleLowerCase()
          .includes(term))
  );
  const mismatches = (result?.rows ?? []).filter((row) => !!row.token).length;

  return (
    <PageContent title="Folder / Filename Audit">
      <PageContentBody>
        <div className={styles.heading}>
          <div>
            <h2>Prepare your Movie library</h2>
            <p>
              Compare folder names with direct video filenames before importing.
              Filename evidence is advisory, not verified movie identity. Scan
              is read-only. Review corrections individually; no files or
              imported Movie records are renamed.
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
          <label className={styles.selection}>
            Movie root folder
            <select
              value={rootId}
              disabled={busy}
              onChange={(event) => {
                setRootId(Number(event.target.value));
                setResult(undefined);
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
              onChange={(event) => {
                setFilter(event.target.value);
                setLimit(50);
              }}
            />
          </label>
          <label className={styles.linkedToggle}>
            <input
              type="checkbox"
              checked={mismatchesOnly}
              onChange={(event) => {
                setMismatchesOnly(event.target.checked);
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
              <strong>{result.rows.length - mismatches}</strong>
              {' · '}Protected: <strong>{result.protected}</strong>
            </div>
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
                      <strong className={styles.folder}>{row.folder}</strong>
                      <div className={styles.files}>
                        {row.files.length
                          ? row.files.map((file) => (
                              <div key={file.name}>{file.name}</div>
                            ))
                          : 'No direct video evidence'}
                      </div>
                      <div className={styles.review}>
                        <div>{row.reason}</div>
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
                          <span>Manual review</span>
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
          isOpen={!!pending}
          title="Rename this Movie folder?"
          message={
            <div className={styles.confirm}>
              <p>{pending?.folder}</p>
              <p>→ {pending?.suggestedFolder}</p>
              <p>
                Confirm the filename identifies the intended movie. All files
                and subtitles stay inside the folder. No provider IDs change.
                The root must be writable.
              </p>
            </div>
          }
          confirmLabel="Confirm rename"
          kind={kinds.WARNING}
          onCancel={() => setPending(undefined)}
          onConfirm={async () => {
            const row = pending;
            setPending(undefined);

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
