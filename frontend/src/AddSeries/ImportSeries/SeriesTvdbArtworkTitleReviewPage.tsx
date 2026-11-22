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
import styles from './SeriesMetadataTitleReviewPage.css';

const apiRoot = '/api/v3';
const api = '/series/tvdb-artwork-title-review';
const path = urlBase + apiRoot + api;

interface Row {
  seriesId: number;
  title: string;
  year: number;
  imdbId: string;
}
interface Candidate {
  tvdbId: number;
  title: string;
  year: number;
  verificationToken: string;
}
interface Options {
  candidates: Candidate[];
}

function SeriesTvdbArtworkTitleReviewPage() {
  const queue = useApiQuery<Row[]>({
    path: api,
    apiRoot,
    queryOptions: { staleTime: 0 },
  });
  const [filter, setFilter] = useState('');
  const [limit, setLimit] = useState(30);
  const [searchTerms, setSearchTerms] = useState<Record<number, string>>({});
  const [options, setOptions] = useState<Record<number, Options>>({});
  const [choices, setChoices] = useState<Record<number, number>>({});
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
        String(row.year).includes(term) ||
        row.imdbId.toLocaleLowerCase().includes(term)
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
        const exact = result.candidates.filter(
          (candidate) =>
            candidate.title.trim().toLocaleLowerCase() ===
              row?.title.trim().toLocaleLowerCase() &&
            row?.year > 0 &&
            candidate.year === row.year
        );
        // Unique exact matches are suggestions, never automatically applied.
        setChoices((current) => ({
          ...current,
          [id]: exact.length === 1 ? exact[0].tvdbId : 0,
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
            .map((row) => loadCandidates(row.seriesId, row.title))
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
      setChoices((current) => ({ ...current, [id]: 0 }));
    },
    []
  );

  const changeChoice = useCallback(
    (event: React.ChangeEvent<HTMLSelectElement>) => {
      const id = Number(event.currentTarget.dataset.seriesId);
      const value = Number(event.currentTarget.value);
      setChoices((current) => ({ ...current, [id]: value }));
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
    [loadCandidates, queue.data, searchTerms]
  );

  const apply = useCallback(
    async (event: React.MouseEvent<HTMLButtonElement>) => {
      const id = Number(event.currentTarget.dataset.seriesId);
      const selected = options[id]?.candidates.find(
        (candidate) =>
          candidate.tvdbId === choices[id] && !!candidate.verificationToken
      );
      const row = queue.data?.find((item) => item.seriesId === id);
      const search = (searchTerms[id] ?? row?.title ?? '').trim();

      if (applying || !selected || search !== lookupTerms.current[id]) {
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
            tvdbId: selected.tvdbId,
            searchTerm: lookupTerms.current[id],
            verificationToken: selected.verificationToken,
            confirm: true,
          },
        });
        setMessage(
          'Verified TVDb artwork ID linked. IMDb remains primary; episode identities, monitoring and files were not changed. Refresh the Series to retrieve artwork.'
        );
        queue.refetch();
      } catch {
        setMessage(
          'TVDb artwork link was not applied. Identity evidence may have changed; search again.'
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
    <PageContent title="Manage TVDb Titles">
      <PageContentBody>
        <div className={styles.heading}>
          <div>
            <h2>Manage TVDb Titles</h2>
            <p>
              Match IMDb-owned Series to a verified TVDb ID for artwork. TVDb
              may be disabled as a metadata provider; artwork is a separate
              source. Linking an ID never converts an IMDb-primary Series to
              TVDb. When no verified counterpart exists, keep the Series on IMDb
              without inventing a match.
            </p>
          </div>
          <Link to="/series/settings/metadatasource">
            Back to Series providers
          </Link>
        </div>
        <div className={styles.controls}>
          <label>
            Filter Series
            <input
              type="search"
              value={filter}
              placeholder="Title, IMDb ID or year…"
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
          <strong>{rows.length}</strong> IMDb Series without TVDb artwork IDs
        </p>
        {queue.isFetching && !queue.data ? <LoadingIndicator /> : null}
        {queue.isError ? (
          <Alert kind={kinds.DANGER}>
            Unable to load the TVDb artwork link queue.
          </Alert>
        ) : null}
        <div className={styles.scroll}>
          <div className={styles.table}>
            <div className={styles.tableHeader}>
              <span>Current IMDb Series</span>
              <span>Search TVDb title</span>
              <span>TVDb artwork match</span>
              <span>Action</span>
            </div>
            {visible.map((row) => {
              const search = searchTerms[row.seriesId] ?? row.title;
              const currentSearch =
                search.trim() === (lookupTerms.current[row.seriesId] ?? '');
              const selection = options[row.seriesId]?.candidates.find(
                (candidate) => candidate.tvdbId === choices[row.seriesId]
              );
              let emptyOption = 'Searching TVDb…';

              if (failed[row.seriesId]) {
                emptyOption = 'Lookup failed — retry';
              } else if (options[row.seriesId]) {
                emptyOption = 'Select a verified TVDb title…';
              }

              return (
                <div key={row.seriesId} className={styles.tableRow}>
                  <div className={styles.seriesTitle}>
                    <strong>{row.title}</strong>
                    <small>
                      {row.year || '?'} · IMDb {row.imdbId}
                    </small>
                  </div>
                  <div className={styles.searchGroup}>
                    <input
                      type="search"
                      data-series-id={row.seriesId}
                      aria-label={`Search TVDb title for ${row.title}`}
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
                      aria-label={`TVDb artwork match for ${row.title}`}
                      value={currentSearch ? choices[row.seriesId] ?? 0 : 0}
                      onChange={changeChoice}
                    >
                      <option value={0}>{emptyOption}</option>
                      {(options[row.seriesId]?.candidates ?? []).map(
                        (candidate) => (
                          <option
                            key={candidate.tvdbId}
                            value={candidate.tvdbId}
                          >
                            {candidate.title} ({candidate.year || '?'}) ·{' '}
                            {candidate.tvdbId}
                          </option>
                        )
                      )}
                    </select>
                  </div>
                  <div className={styles.actions}>
                    <button
                      type="button"
                      data-series-id={row.seriesId}
                      disabled={applying > 0 || !selection || !currentSearch}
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
          <p className={styles.empty}>All IMDb Series have linked TVDb IDs.</p>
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

export default SeriesTvdbArtworkTitleReviewPage;
