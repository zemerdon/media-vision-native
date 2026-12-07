import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import { Link } from 'react-router-dom';
import Alert from 'Components/Alert';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { kinds } from 'Helpers/Props';
import fetchJson, { urlBase } from 'Utilities/Fetch/fetchJson';
import selectBestTvdbTitleCandidate from './selectBestTvdbTitleCandidate';
import styles from './SeriesMetadataTitleReviewPage.css';

const apiRoot = '/api/v3';
const api = '/series/metadata-title-review';
const path = urlBase + apiRoot + api;
interface QueueRow {
  seriesId: number;
  title: string;
  year: number;
  imdbId: string;
  tvdbId: number;
  status: string;
  reason: string;
}
interface Candidate {
  tvdbId: number;
  title: string;
  year: number;
  verificationToken: string;
}
interface Options {
  candidates: Candidate[];
  title?: string;
  imdbTitle?: string;
  imdbYear?: number;
  reason: string;
  error?: string;
}

function getEmptyMatchLabel(data?: Options): string {
  if (!data) {
    return 'Searching TVDb…';
  }

  if (data.error) {
    return 'Search failed — retry';
  }

  if (data.candidates.length > 0) {
    return 'Choose TVDb title…';
  }

  return 'No verified TVDb match';
}

function SeriesMetadataTitleReviewPage() {
  const queue = useApiQuery<QueueRow[]>({
    path: api,
    apiRoot,
    queryOptions: { staleTime: 0 },
  });
  const [filter, setFilter] = useState('');
  const [limit, setLimit] = useState(30);
  const [options, setOptions] = useState<Record<number, Options>>({});
  const [choices, setChoices] = useState<Record<number, number>>({});
  const [searchTerms, setSearchTerms] = useState<Record<number, string>>({});
  const [message, setMessage] = useState('');
  const [scanning, setScanning] = useState(false);
  const [progress, setProgress] = useState({ done: 0, total: 0 });
  const [applying, setApplying] = useState(0);
  const requests = useRef(new Set<string>());
  const latestRequest = useRef<Record<number, number>>({});
  const lookupTerms = useRef<Record<number, string>>({});
  const active = useRef(true);
  useEffect(() => {
    active.current = true;

    return () => {
      active.current = false;
    };
  }, []);

  const rows = useMemo(() => {
    const term = filter.trim().toLowerCase();
    const all = queue.data ?? [];
    return term
      ? all.filter((row) =>
          [row.title, row.imdbId, row.reason, String(row.tvdbId)].some((item) =>
            String(item ?? '')
              .toLowerCase()
              .includes(term)
          )
        )
      : all;
  }, [queue.data, filter]);
  const visible = useMemo(() => rows.slice(0, limit), [rows, limit]);

  const loadCandidates = useCallback(async (id: number, term = '') => {
    const key = `${String(id)}:${term}`;

    if (requests.current.has(key)) {
      return;
    }

    requests.current.add(key);
    const generation = (latestRequest.current[id] || 0) + 1;
    latestRequest.current[id] = generation;

    try {
      const response = await fetchJson<Options, void>({
        path: `${path}/candidates?seriesId=${id}&searchTerm=${encodeURIComponent(
          term
        )}`,
        headers: { 'X-Api-Key': window.MediaVision.apiKey },
      });

      if (active.current && latestRequest.current[id] === generation) {
        lookupTerms.current[id] = term;
        setOptions((current) => ({ ...current, [id]: response }));
        setChoices((current) => ({
          ...current,
          [id]: selectBestTvdbTitleCandidate(response),
        }));
      }
    } catch {
      if (active.current && latestRequest.current[id] === generation) {
        delete lookupTerms.current[id];
        setChoices((current) => ({ ...current, [id]: 0 }));
        setOptions((current) => ({
          ...current,
          [id]: {
            candidates: [],
            reason: 'TVDb lookup failed. Retry.',
            error: 'Provider lookup failed',
          },
        }));
      }
    } finally {
      requests.current.delete(key);
    }
  }, []);

  // Bound initial candidate lookups to the visible page, two at a time.
  useEffect(() => {
    let cancelled = false;
    const pending = visible
      .filter(
        (row) =>
          options[row.seriesId] === undefined &&
          searchTerms[row.seriesId] === undefined
      )
      .slice(0, 12);

    const run = async () => {
      for (let i = 0; i < pending.length; i += 2) {
        if (cancelled) {
          break;
        }

        await Promise.all(
          pending
            .slice(i, i + 2)
            .map((row) => loadCandidates(row.seriesId, row.title.trim()))
        );
      }
    };

    run();

    return () => {
      cancelled = true;
    };
  }, [visible, options, searchTerms, loadCandidates]);

  const changeFilter = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      setFilter(event.currentTarget.value);
      setLimit(30);
    },
    []
  );
  const changeSearch = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      // React releases currentTarget after the handler returns. Capture
      // input values before passing a callback to a deferred state update.
      const input = event.currentTarget;
      const id = Number(input.dataset.seriesId);
      const value = input.value;
      setSearchTerms((current) => ({
        ...current,
        [id]: value,
      }));
    },
    []
  );
  const changeCandidate = useCallback(
    (event: React.ChangeEvent<HTMLSelectElement>) => {
      const input = event.currentTarget;
      const id = Number(input.dataset.seriesId);
      const value = Number(input.value);
      setChoices((current) => ({
        ...current,
        [id]: value,
      }));
    },
    []
  );
  const searchRow = useCallback(
    (event: React.MouseEvent<HTMLButtonElement>) => {
      const id = Number(event.currentTarget.dataset.seriesId);
      const row = queue.data?.find((item) => item.seriesId === id);
      const term = (searchTerms[id] ?? row?.title ?? '').trim();
      setChoices((current) => ({ ...current, [id]: 0 }));
      setOptions((current) => {
        const next = { ...current };
        delete next[id];
        return next;
      });
      loadCandidates(id, term);
    },
    [loadCandidates, searchTerms, queue.data]
  );

  const scanRemaining = useCallback(async () => {
    if (scanning || applying) {
      return;
    }

    setScanning(true);
    setMessage('');

    try {
      const ids = await fetchJson<number[], void>({
        path: `${path}/scan-targets`,
        headers: { 'X-Api-Key': window.MediaVision.apiKey },
      });
      setProgress({ done: 0, total: ids.length });
      let found = 0;

      for (let i = 0; i < ids.length && active.current; i += 10) {
        const chunk = ids.slice(i, i + 10);
        const response = await fetchJson<
          {
            blocked: number;
            scanned: number;
            ready: number;
          },
          { seriesIds: number[] }
        >({
          path: `${path}/scan`,
          method: 'POST',
          headers: { 'X-Api-Key': window.MediaVision.apiKey },
          body: { seriesIds: chunk },
        });
        found += response.blocked;

        if (active.current) {
          setProgress({ done: i + chunk.length, total: ids.length });
        }
      }

      if (active.current) {
        setOptions({});
        setMessage(
          `Scanned ${ids.length} IMDb Series; ${found} still need review. Approved matches stay reconciled.`
        );
        queue.refetch();
      }
    } catch {
      if (active.current) {
        setMessage(
          'Scan interrupted. Completed results remain saved; retry to finish.'
        );
        queue.refetch();
      }
    } finally {
      if (active.current) {
        setScanning(false);
      }
    }
  }, [scanning, applying, queue]);

  const applyCandidate = useCallback(
    async (event: React.MouseEvent<HTMLButtonElement>) => {
      const id = Number(event.currentTarget.dataset.seriesId);
      const candidate = options[id]?.candidates.find(
        (item) => item.tvdbId === choices[id] && !!item.verificationToken
      );

      if (!candidate || scanning || applying) {
        return;
      }

      setApplying(id);
      setMessage('');

      try {
        await fetchJson<
          unknown,
          {
            seriesId: number;
            tvdbId: number;
            searchTerm: string;
            verificationToken: string;
            confirm: boolean;
          }
        >({
          path: `${path}/confirm`,
          method: 'POST',
          headers: { 'X-Api-Key': window.MediaVision.apiKey },
          body: {
            seriesId: id,
            tvdbId: candidate.tvdbId,
            searchTerm: lookupTerms.current[id] ?? '',
            verificationToken: candidate.verificationToken,
            confirm: true,
          },
        });

        if (active.current) {
          setMessage(
            'TVDb identity confirmed and saved. This title will not need repeat review unless provider evidence changes.'
          );
          queue.refetch();
        }
      } catch {
        if (active.current) {
          setMessage(
            'Conversion was not applied. Check the current TVDb candidate and try again.'
          );
          loadCandidates(id, lookupTerms.current[id] ?? '');
        }
      } finally {
        if (active.current) {
          setApplying(0);
        }
      }
    },
    [options, choices, scanning, applying, queue, loadCandidates]
  );

  const refreshQueue = useCallback(() => {
    queue.refetch();
  }, [queue]);
  const showMore = useCallback(() => {
    setLimit((value) => value + 30);
  }, []);
  const busy = scanning || applying > 0;

  return (
    <PageContent title="Manage TVDb Titles">
      <PageContentBody>
        <div className={styles.heading}>
          <div>
            <h2 data-mv-heading="page">Manage TVDb Titles</h2>
            <p>
              Resolve IMDb-owned Series skipped during bulk conversion. Confirm
              a provider identity once and Media Vision retains it across
              refreshes and future source changes.
            </p>
          </div>
          <Link to="/series/settings/metadatasource">
            Back to Series providers
          </Link>
        </div>
        <div className={styles.controls}>
          <label>
            Filter titles and reasons
            <input
              type="search"
              value={filter}
              placeholder="Title, IMDb ID or reason…"
              onChange={changeFilter}
            />
          </label>
          <button type="button" disabled={busy} onClick={scanRemaining}>
            {scanning ? 'Scanning…' : 'Scan remaining IMDb titles'}
          </button>
          <button type="button" disabled={busy} onClick={refreshQueue}>
            Refresh queue
          </button>
        </div>
        {scanning ? (
          <p role="status" className={styles.progress}>
            Scanned {progress.done} / {progress.total}; each batch is saved.
          </p>
        ) : null}
        {message ? (
          <p className={styles.message} role="status">
            {message}
          </p>
        ) : null}
        <p className={styles.summary}>
          <strong>{rows.length}</strong> needing review
          {filter ? ` (${queue.data?.length ?? 0} total)` : ''}
        </p>
        {queue.isFetching && !queue.data ? <LoadingIndicator /> : null}
        {queue.isError ? (
          <Alert kind={kinds.DANGER}>
            The saved review queue could not be loaded.
          </Alert>
        ) : null}
        <div className={styles.scroll}>
          <div className={styles.table}>
            <div className={styles.tableHeader}>
              <span>Current IMDb Series</span>
              <span>Search TVDb title</span>
              <span>TVDb match</span>
              <span>Action</span>
            </div>
            {visible.map((row) => {
              const data = options[row.seriesId];
              const search = searchTerms[row.seriesId] ?? row.title;
              const selected = data?.candidates?.find(
                (item) => item.tvdbId === choices[row.seriesId]
              );
              const isCurrentSearch =
                search.trim() === (lookupTerms.current[row.seriesId] ?? '');
              return (
                <div key={row.seriesId} className={styles.tableRow}>
                  <div className={styles.seriesTitle} title={row.reason}>
                    <strong>{row.title}</strong>
                    <small>
                      {row.year || '?'} · {row.imdbId || 'No IMDb ID'}
                    </small>
                  </div>
                  <div className={styles.searchGroup}>
                    <input
                      type="search"
                      data-series-id={row.seriesId}
                      aria-label={`Search TVDb title for ${row.title}`}
                      placeholder="Search TVDb title…"
                      value={search}
                      onChange={changeSearch}
                    />
                    <button
                      type="button"
                      data-series-id={row.seriesId}
                      aria-label={`Search TVDb for ${row.title}`}
                      disabled={busy}
                      onClick={searchRow}
                    >
                      Search
                    </button>
                  </div>
                  <div className={styles.selection}>
                    <select
                      value={String(choices[row.seriesId] || '')}
                      data-series-id={row.seriesId}
                      aria-label={`TVDb match for ${row.title}`}
                      disabled={busy || !data?.candidates.length}
                      onChange={changeCandidate}
                    >
                      <option value="">{getEmptyMatchLabel(data)}</option>
                      {(data?.candidates ?? []).map((item) => (
                        <option key={item.tvdbId} value={item.tvdbId}>
                          {item.title} ({item.year || '?'}) · TVDb {item.tvdbId}
                        </option>
                      ))}
                    </select>
                  </div>
                  <div className={styles.actions}>
                    <button
                      type="button"
                      data-series-id={row.seriesId}
                      disabled={
                        busy || !isCurrentSearch || !selected?.verificationToken
                      }
                      className={styles.primary}
                      onClick={applyCandidate}
                    >
                      {applying === row.seriesId ? 'Applying…' : 'Apply'}
                    </button>
                  </div>
                </div>
              );
            })}
          </div>
        </div>
        {rows.length === 0 && !queue.isFetching && !queue.isError ? (
          <p className={styles.empty}>
            No saved conflicts. Scan remaining IMDb titles to recover failed
            conversions from earlier releases.
          </p>
        ) : null}
        {visible.length < rows.length ? (
          <button type="button" onClick={showMore}>
            Show more ({rows.length - visible.length} remaining)
          </button>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default SeriesMetadataTitleReviewPage;
