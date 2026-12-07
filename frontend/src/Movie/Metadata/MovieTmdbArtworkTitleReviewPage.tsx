import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import styles from 'AddSeries/ImportSeries/SeriesMetadataTitleReviewPage.css';
import Alert from 'Components/Alert';
import 'Components/NeonAction.css';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarBackButton from 'Components/Page/Toolbar/PageToolbarBackButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { kinds } from 'Helpers/Props';
import fetchJson, { urlBase } from 'Utilities/Fetch/fetchJson';

const apiRoot = '/api/v3';
const api = '/movie/tmdb-artwork-title-review';
const path = urlBase + apiRoot + api;

interface Row {
  movieId: number;
  title: string;
  year: number;
  imdbId: string;
}
interface Candidate {
  tmdbId: number;
  title: string;
  year: number;
  verificationToken: string;
}
interface Options {
  candidates: Candidate[];
}

function MovieTmdbArtworkTitleReviewPage() {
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
          path: `${path}/candidates?movieId=${id}&searchTerm=${encodeURIComponent(
            query
          )}`,
          headers: { 'X-Api-Key': window.MediaVision.apiKey },
        });

        if (lookupTerms.current[id] !== query) {
          return;
        }

        setOptions((current) => ({ ...current, [id]: result }));
        setFailed((current) => ({ ...current, [id]: false }));
        const row = queue.data?.find((item) => item.movieId === id);
        const exact = result.candidates.filter(
          (candidate) =>
            candidate.title.trim().toLocaleLowerCase() ===
              row?.title.trim().toLocaleLowerCase() &&
            row?.year > 0 &&
            candidate.year === row.year
        );
        // Verified best-guess candidates fill the selector; they are NEVER applied automatically.
        setChoices((current) => ({
          ...current,
          [id]: (exact[0] ?? result.candidates[0])?.tmdbId ?? 0,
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
          options[row.movieId] === undefined &&
          searchTerms[row.movieId] === undefined &&
          !pending.current.has(row.movieId)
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
            .map((row) => loadCandidates(row.movieId, row.title))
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
      const id = Number(event.currentTarget.dataset.movieId);
      const value = event.currentTarget.value;
      setSearchTerms((current) => ({ ...current, [id]: value }));
      setChoices((current) => ({ ...current, [id]: 0 }));
    },
    []
  );

  const changeChoice = useCallback(
    (event: React.ChangeEvent<HTMLSelectElement>) => {
      const id = Number(event.currentTarget.dataset.movieId);
      const value = Number(event.currentTarget.value);
      setChoices((current) => ({ ...current, [id]: value }));
    },
    []
  );

  const searchRow = useCallback(
    (event: React.MouseEvent<HTMLButtonElement>) => {
      const id = Number(event.currentTarget.dataset.movieId);
      const row = queue.data?.find((item) => item.movieId === id);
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
      const id = Number(event.currentTarget.dataset.movieId);
      const selected = options[id]?.candidates.find(
        (candidate) =>
          candidate.tmdbId === choices[id] && !!candidate.verificationToken
      );
      const row = queue.data?.find((item) => item.movieId === id);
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
            movieId: number;
            tmdbId: number;
            searchTerm: string;
            verificationToken: string;
            confirm: boolean;
          }
        >({
          path: `${path}/confirm`,
          method: 'POST',
          headers: { 'X-Api-Key': window.MediaVision.apiKey },
          body: {
            movieId: id,
            tmdbId: selected.tmdbId,
            searchTerm: lookupTerms.current[id],
            verificationToken: selected.verificationToken,
            confirm: true,
          },
        });
        setMessage(
          'Verified TMDb artwork ID linked. IMDb remains primary; monitoring, quality profile and files were not changed. Refresh the Movie to retrieve artwork.'
        );
        queue.refetch();
      } catch {
        setMessage(
          'TMDb artwork link was not applied. Identity evidence may have changed; search again.'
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
    <PageContent title="Manage TMDb Titles">
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarBackButton fallback="/movies/import" />
        </PageToolbarSection>
      </PageToolbar>
      <PageContentBody>
        <div className={styles.heading}>
          <div>
            <h2 data-mv-heading="page">Manage TMDb Titles</h2>
            <Alert className={styles.explanation} kind={kinds.INFO}>
              <strong>What does Manage TMDb Titles do?</strong>
              <p>
                Find verified TMDb IDs for IMDb-managed Movies that need
                artwork links. TMDb artwork is independent of the primary
                metadata provider. Review the match and explicitly apply the
                link; leave uncertain matches unlinked. Primary metadata,
                monitoring, profiles and media files remain unchanged.
              </p>
            </Alert>
          </div>
        </div>
        <div className={styles.controls}>
          <label>
            Filter Movies
            <input
              type="search"
              value={filter}
              placeholder="Title, IMDb ID or year…"
              onChange={changeFilter}
            />
          </label>
          <button className="mv-neon-action" type="button" disabled={applying > 0} onClick={refresh}>
            Refresh
          </button>
        </div>
        {message ? (
          <p role="status" className={styles.message}>
            {message}
          </p>
        ) : null}
        <p className={styles.summary}>
          <strong>{rows.length}</strong> IMDb-primary Movies missing a TMDb
          artwork ID
        </p>
        {queue.isFetching && !queue.data ? <LoadingIndicator /> : null}
        {queue.isError ? (
          <Alert kind={kinds.DANGER}>
            Unable to load the TMDb artwork link queue.
          </Alert>
        ) : null}
        <div className={styles.scroll}>
          <div className={styles.table}>
            <div className={styles.tableHeader}>
              <span>Current IMDb Movies</span>
              <span>Search TMDb title</span>
              <span>TMDb artwork match</span>
              <span>Action</span>
            </div>
            {visible.map((row) => {
              const search = searchTerms[row.movieId] ?? row.title;
              const currentSearch =
                search.trim() === (lookupTerms.current[row.movieId] ?? '');
              const selection = options[row.movieId]?.candidates.find(
                (candidate) => candidate.tmdbId === choices[row.movieId]
              );
              let emptyOption = 'Searching TMDb…';

              if (failed[row.movieId]) {
                emptyOption = 'Lookup failed — retry';
              } else if (options[row.movieId]) {
                emptyOption = 'Select a verified TMDb title…';
              }

              return (
                <div key={row.movieId} className={styles.tableRow}>
                  <div className={styles.seriesTitle}>
                    <strong>{row.title}</strong>
                    <small>
                      {row.year || '?'} · IMDb {row.imdbId}
                    </small>
                  </div>
                  <div className={styles.searchGroup}>
                    <input
                      type="search"
                      data-movie-id={row.movieId}
                      aria-label={`Search TMDb title for ${row.title}`}
                      value={search}
                      onChange={changeSearch}
                    />
                    <button className="mv-neon-action"
                      type="button"
                      data-movie-id={row.movieId}
                      disabled={applying > 0}
                      onClick={searchRow}
                    >
                      Search
                    </button>
                  </div>
                  <div className={styles.selection}>
                    <select
                      data-movie-id={row.movieId}
                      aria-label={`TMDb artwork match for ${row.title}`}
                      value={currentSearch ? choices[row.movieId] ?? 0 : 0}
                      onChange={changeChoice}
                    >
                      <option value={0}>{emptyOption}</option>
                      {(options[row.movieId]?.candidates ?? []).map(
                        (candidate) => (
                          <option
                            key={candidate.tmdbId}
                            value={candidate.tmdbId}
                          >
                            {candidate.title} ({candidate.year || '?'}) ·{' '}
                            {candidate.tmdbId}
                          </option>
                        )
                      )}
                    </select>
                  </div>
                  <div className={styles.actions}>
                    <button className="mv-neon-action"
                      type="button"
                      data-movie-id={row.movieId}
                      disabled={applying > 0 || !selection || !currentSearch}
                      onClick={apply}
                    >
                      {applying === row.movieId ? 'Applying…' : 'Apply'}
                    </button>
                  </div>
                </div>
              );
            })}
          </div>
        </div>
        {!queue.isFetching && visible.length === 0 ? (
          <p className={styles.empty}>
            No IMDb-primary Movies need a TMDb artwork link.
          </p>
        ) : null}
        {rows.length > limit ? (
          <button className="mv-neon-action" type="button" onClick={showMore}>
            Show more
          </button>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default MovieTmdbArtworkTitleReviewPage;
