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
import {
  selectSeriesTitleReviewMatch,
  seriesTitleReviewConfidenceLabel,
  seriesTitleReviewSearchTerm,
  seriesTitleReviewStatus,
  seriesTitleReviewTitlesAgree,
} from './selectSeriesTitleReviewMatch';
import styles from './SeriesMetadataTitleReviewPage.css';

const apiRoot = '/api/v3';
const api = '/series/imdb-title-review';
const path = urlBase + apiRoot + api;

interface Row {
  seriesId: number;
  title: string;
  folderName: string;
  year: number;
  tvdbId: number;
  imdbId: string;
  metadataSource: string;
}
interface Candidate {
  imdbId: string;
  title: string;
  year: number;
  confidence: 'verified' | 'perfect' | 'suggested';
  verificationToken: string;
}
interface Options {
  candidates: Candidate[];
}

function SeriesImdbTitleReviewPage() {
  const queue = useApiQuery<Row[]>({
    path: api,
    apiRoot,
    queryOptions: { staleTime: 0 },
  });
  const [filter, setFilter] = useState('');
  const [limit, setLimit] = useState(30);
  const [searchTerms, setSearchTerms] = useState<Record<number, string>>({});
  const [options, setOptions] = useState<Record<number, Options>>({});
  const [choices, setChoices] = useState<Record<number, string>>({});
  const [applying, setApplying] = useState(0);
  const [message, setMessage] = useState('');
  const [failed, setFailed] = useState<Record<number, boolean>>({});
  const lookupTerms = useRef<Record<number, string>>({});
  const pending = useRef<Set<number>>(new Set());

  const rows = useMemo(() => {
    const term = filter.trim().toLocaleLowerCase();
    return (queue.data ?? []).filter(
      (row) =>
        !term ||
        row.title.toLocaleLowerCase().includes(term) ||
        row.folderName.toLocaleLowerCase().includes(term) ||
        (row.imdbId ?? '').toLocaleLowerCase().includes(term) ||
        String(row.year).includes(term) ||
        String(row.tvdbId).includes(term)
    );
  }, [queue.data, filter]);
  const visible = useMemo(() => rows.slice(0, limit), [rows, limit]);

  const loadCandidates = useCallback(
    async (id: number, term: string) => {
      const query = term.trim();

      if (!query || pending.current.has(id)) {
        return;
      }

      pending.current.add(id);
      lookupTerms.current[id] = query;

      try {
        const result = await fetchJson<Options, void>({
          path: `${path}/candidates?seriesId=${id}&searchTerm=${encodeURIComponent(
            query
          )}`,
          headers: { 'X-Api-Key': window.MediaVision.apiKey },
        });

        if (lookupTerms.current[id] !== query) {
          return;
        }

        setOptions((current) => ({ ...current, [id]: result }));
        setFailed((current) => ({ ...current, [id]: false }));
        const row = queue.data?.find((item) => item.seriesId === id);
        const best = row
          ? selectSeriesTitleReviewMatch(
              row.folderName,
              result.candidates,
              'imdb'
            )
          : undefined;
        // The Library Import diagnostic proposes a match for review only.
        setChoices((current) => ({
          ...current,
          [id]: best?.imdbId ?? '',
        }));
      } catch {
        if (lookupTerms.current[id] === query) {
          setFailed((current) => ({ ...current, [id]: true }));
          setOptions((current) => ({ ...current, [id]: { candidates: [] } }));
        }
      } finally {
        pending.current.delete(id);
      }
    },
    [queue.data]
  );

  useEffect(() => {
    let active = true;
    const upcoming = visible
      .filter(
        (row) =>
          options[row.seriesId] === undefined &&
          searchTerms[row.seriesId] === undefined &&
          !pending.current.has(row.seriesId)
      )
      .slice(0, 10);

    const lookup = async () => {
      for (let i = 0; i < upcoming.length; i += 2) {
        if (!active) {
          return;
        }

        await Promise.all(
          upcoming
            .slice(i, i + 2)
            .map((row) =>
              loadCandidates(
                row.seriesId,
                seriesTitleReviewSearchTerm(row.folderName)
              )
            )
        );
      }
    };

    lookup();

    return () => {
      active = false;
    };
  }, [visible, options, searchTerms, loadCandidates]);

  const changeSearch = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      const id = Number(event.currentTarget.dataset.seriesId);
      const value = event.currentTarget.value;
      setSearchTerms((current) => ({ ...current, [id]: value }));
      setChoices((current) => ({ ...current, [id]: '' }));
    },
    []
  );

  const changeChoice = useCallback(
    (event: React.ChangeEvent<HTMLSelectElement>) => {
      const id = Number(event.currentTarget.dataset.seriesId);
      const value = event.currentTarget.value;
      setChoices((current) => ({ ...current, [id]: value }));
    },
    []
  );

  const searchRow = useCallback(
    (event: React.MouseEvent<HTMLButtonElement>) => {
      const id = Number(event.currentTarget.dataset.seriesId);
      const row = queue.data?.find((item) => item.seriesId === id);
      const term = (
        searchTerms[id] ?? seriesTitleReviewSearchTerm(row?.folderName ?? '')
      ).trim();
      setChoices((current) => ({ ...current, [id]: '' }));
      setOptions((current) => {
        const next = { ...current };
        delete next[id];
        return next;
      });
      loadCandidates(id, term);
    },
    [loadCandidates, queue.data, searchTerms]
  );

  const apply = useCallback(
    async (event: React.MouseEvent<HTMLButtonElement>) => {
      const id = Number(event.currentTarget.dataset.seriesId);
      const selected = options[id]?.candidates.find(
        (candidate) =>
          candidate.imdbId === choices[id] && !!candidate.verificationToken
      );
      const row = queue.data?.find((item) => item.seriesId === id);
      const search = (
        searchTerms[id] ?? seriesTitleReviewSearchTerm(row?.folderName ?? '')
      ).trim();

      if (applying || !selected || !row || search !== lookupTerms.current[id]) {
        return;
      }

      const replaceExisting = !!row.imdbId && row.imdbId !== selected.imdbId;

      if (replaceExisting && row.metadataSource === 'imdb') {
        setMessage(
          'This IMDb ID owns the Series episode identities. Use the protected Fix Match workflow to correct a primary ID.'
        );
        return;
      }

      const confirmDifferentTitle = !seriesTitleReviewTitlesAgree(
        row.folderName,
        selected.title
      );

      if (
        (replaceExisting || confirmDifferentTitle) &&
        !window.confirm(
          `Confirm IMDb match for folder "${
            row.folderName
          }"?\n\nCurrent IMDb: ${row.imdbId || 'none'}\nSelected IMDb: ${
            selected.imdbId
          } — ${selected.title} (${
            selected.year || '?'
          })\n\nThis only changes the linked IMDb ID. It cannot replace a primary identity.`
        )
      ) {
        return;
      }

      setApplying(id);
      setMessage('');

      try {
        await fetchJson<
          unknown,
          {
            seriesId: number;
            imdbId: string;
            searchTerm: string;
            verificationToken: string;
            confirm: boolean;
            replaceExisting: boolean;
            confirmDifferentTitle: boolean;
          }
        >({
          path: `${path}/confirm`,
          method: 'POST',
          headers: { 'X-Api-Key': window.MediaVision.apiKey },
          body: {
            seriesId: id,
            imdbId: selected.imdbId,
            searchTerm: lookupTerms.current[id],
            verificationToken: selected.verificationToken,
            confirm: true,
            replaceExisting,
            confirmDifferentTitle,
          },
        });
        setMessage(
          'IMDb identity confirmed. The selected primary metadata provider, episodes, monitoring and files were not changed.'
        );
        queue.refetch();
      } catch {
        setMessage(
          'IMDb match was not applied. Identity evidence may have changed; search again.'
        );
        loadCandidates(id, lookupTerms.current[id]);
      } finally {
        setApplying(0);
      }
    },
    [applying, options, choices, queue, searchTerms, loadCandidates]
  );

  const changeFilter = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      const value = event.currentTarget.value;
      setFilter(value);
      setLimit(30);
    },
    []
  );
  const refresh = useCallback(() => {
    queue.refetch();
  }, [queue]);
  const showMore = useCallback(() => {
    setLimit((value) => value + 30);
  }, []);

  return (
    <PageContent title="Manage IMDb Titles">
      <PageContentBody>
        <div className={styles.heading}>
          <div>
            <h2>Manage IMDb Titles</h2>
            <p>
              Audit every existing Series folder against the IMDb index,
              regardless of primary metadata provider. Compare existing IDs with
              suggested matches, resolve missing identities and review
              conflicts. Primary metadata, episodes and files remain unchanged.
            </p>
          </div>
          <Link to="/add/import">Back to Library Import</Link>
        </div>
        <div className={styles.controls}>
          <label>
            Filter Series
            <input
              type="search"
              value={filter}
              placeholder="Folder, title, IMDb/TVDb ID or year…"
              onChange={changeFilter}
            />
          </label>
          <button type="button" disabled={applying > 0} onClick={refresh}>
            Refresh
          </button>
        </div>
        {message ? (
          <p role="status" className={styles.message}>
            {message}
          </p>
        ) : null}
        <p className={styles.summary}>
          <strong>{rows.length}</strong> Series folders · IMDb identity audit
        </p>
        {queue.isFetching && !queue.data ? <LoadingIndicator /> : null}
        {queue.isError ? (
          <Alert kind={kinds.DANGER}>
            Unable to load the IMDb title queue.
          </Alert>
        ) : null}
        <div className={styles.scroll}>
          <div className={styles.table}>
            <div className={styles.tableHeader}>
              <span>Series folder / current IMDb ID</span>
              <span>Search IMDb title</span>
              <span>Suggested IMDb match / status</span>
              <span>Action</span>
            </div>
            {visible.map((row) => {
              const search =
                searchTerms[row.seriesId] ??
                seriesTitleReviewSearchTerm(row.folderName);
              const currentSearch =
                search.trim() === (lookupTerms.current[row.seriesId] ?? '');
              const selection = options[row.seriesId]?.candidates.find(
                (candidate) => candidate.imdbId === choices[row.seriesId]
              );
              let emptyOption = 'Searching IMDb…';

              if (failed[row.seriesId]) {
                emptyOption = 'Lookup failed — retry';
              } else if (options[row.seriesId]) {
                emptyOption = 'Choose an IMDb title…';
              }

              return (
                <div key={row.seriesId} className={styles.tableRow}>
                  <div className={styles.seriesTitle}>
                    <strong title={row.folderName}>{row.folderName}</strong>
                    <small>
                      Current IMDb: {row.imdbId || 'Missing'} · TVDb{' '}
                      {row.tvdbId || '—'} · {row.metadataSource.toUpperCase()}{' '}
                      primary
                    </small>
                  </div>
                  <div className={styles.searchGroup}>
                    <input
                      type="search"
                      data-series-id={row.seriesId}
                      aria-label={`Search IMDb title for ${row.title}`}
                      value={search}
                      onChange={changeSearch}
                    />
                    <button
                      type="button"
                      data-series-id={row.seriesId}
                      disabled={applying > 0}
                      onClick={searchRow}
                    >
                      Search
                    </button>
                  </div>
                  <div className={styles.selection}>
                    <select
                      data-series-id={row.seriesId}
                      aria-label={`IMDb match for ${row.title}`}
                      value={currentSearch ? choices[row.seriesId] ?? '' : ''}
                      onChange={changeChoice}
                    >
                      <option value="">{emptyOption}</option>
                      {(options[row.seriesId]?.candidates ?? []).map(
                        (candidate) => (
                          <option
                            key={candidate.imdbId}
                            value={candidate.imdbId}
                          >
                            {candidate.title} ({candidate.year || '?'}) ·{' '}
                            {candidate.imdbId} ·{' '}
                            {seriesTitleReviewConfidenceLabel(
                              candidate.confidence
                            )}
                          </option>
                        )
                      )}
                    </select>
                    <small className={styles.reviewStatus}>
                      {seriesTitleReviewStatus(
                        row.imdbId ?? '',
                        selection?.imdbId ?? '',
                        selection?.confidence,
                        failed[row.seriesId],
                        !!options[row.seriesId]
                      )}
                    </small>
                  </div>
                  <div className={styles.actions}>
                    <button
                      type="button"
                      data-series-id={row.seriesId}
                      disabled={
                        applying > 0 ||
                        !selection ||
                        !currentSearch ||
                        (row.metadataSource === 'imdb' &&
                          !!row.imdbId &&
                          row.imdbId !== selection.imdbId)
                      }
                      onClick={apply}
                    >
                      {applying === row.seriesId ? 'Applying…' : 'Apply'}
                    </button>
                  </div>
                </div>
              );
            })}
          </div>
        </div>
        {!queue.isFetching && visible.length === 0 ? (
          <p className={styles.empty}>
            No Series folders found for the IMDb identity audit.
          </p>
        ) : null}
        {rows.length > limit ? (
          <button type="button" onClick={showMore}>
            Show more
          </button>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default SeriesImdbTitleReviewPage;
