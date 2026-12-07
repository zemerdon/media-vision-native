/* eslint-disable react/jsx-no-bind, no-nested-ternary -- existing Movie review row handlers and candidate rendering. */
import React, { useCallback, useMemo, useState } from 'react';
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
import VerifiedImdbEnrichment from 'System/Backup/VerifiedImdbEnrichment';
import fetchJson, { urlBase } from 'Utilities/Fetch/fetchJson';

const apiRoot = '/api/v3';
const api = '/movie/imdb-title-review';
const path = urlBase + apiRoot + api;

interface Row {
  movieId: number;
  title: string;
  year: number;
  tmdbId: number;
  imdbId: string | null;
  metadataSource: string;
}

interface Candidate {
  imdbId: string;
  title: string;
  year: number;
  verificationToken: string;
  evidence: 'tmdb-crosswalk' | 'title-year-review';
}

interface Options {
  candidates: Candidate[];
}

function MovieImdbTitleReviewPage() {
  const queue = useApiQuery<Row[]>({
    path: api,
    apiRoot,
    queryOptions: { staleTime: 0 },
  });
  const [filter, setFilter] = useState('');
  const [includeLinked, setIncludeLinked] = useState(false);
  const [limit, setLimit] = useState(30);
  const [options, setOptions] = useState<Record<number, Options>>({});
  const [searchTerms, setSearchTerms] = useState<Record<number, string>>({});
  const [choices, setChoices] = useState<Record<number, string>>({});
  const [lookupTerms, setLookupTerms] = useState<Record<number, string>>({});
  const [lookupFailed, setLookupFailed] = useState<Record<number, boolean>>({});
  const [workingId, setWorkingId] = useState(0);
  const [message, setMessage] = useState('');

  const rows = useMemo(() => {
    const term = filter.trim().toLocaleLowerCase();

    return (queue.data ?? []).filter(
      (row) =>
        (includeLinked || !row.imdbId?.trim()) &&
        (!term ||
          row.title.toLocaleLowerCase().includes(term) ||
          String(row.year).includes(term) ||
          String(row.tmdbId).includes(term) ||
          (row.imdbId ?? '').toLocaleLowerCase().includes(term))
    );
  }, [queue.data, filter, includeLinked]);
  const visible = useMemo(() => rows.slice(0, limit), [rows, limit]);

  const verify = useCallback(
    async (movieId: number) => {
      const movie = queue.data?.find((row) => row.movieId === movieId);
      const term = (searchTerms[movieId] ?? movie?.title ?? '').trim();

      if (workingId || !term || term.length > 120) {
        return;
      }

      setWorkingId(movieId);
      setMessage('');
      setChoices((current) => ({ ...current, [movieId]: '' }));
      setLookupTerms((current) => ({ ...current, [movieId]: term }));
      setOptions((current) => {
        const next = { ...current };
        delete next[movieId];
        return next;
      });

      try {
        const result = await fetchJson<Options, void>({
          path: `${path}/candidates?movieId=${movieId}&searchTerm=${encodeURIComponent(
            term
          )}`,
          headers: { 'X-Api-Key': window.MediaVision.apiKey },
        });

        setOptions((current) => ({ ...current, [movieId]: result }));
        setLookupFailed((current) => ({ ...current, [movieId]: false }));
      } catch {
        setLookupFailed((current) => ({ ...current, [movieId]: true }));
      } finally {
        setWorkingId(0);
      }
    },
    [workingId, queue.data, searchTerms]
  );

  const link = useCallback(
    async (movieId: number) => {
      if (workingId) {
        return;
      }

      const row = queue.data?.find((item) => item.movieId === movieId);
      const candidate = options[movieId]?.candidates.find(
        (item) => item.imdbId === choices[movieId]
      );
      const term = (searchTerms[movieId] ?? row?.title ?? '').trim();

      if (
        !row ||
        row.imdbId ||
        !candidate?.verificationToken ||
        term !== lookupTerms[movieId]
      ) {
        return;
      }

      if (
        !window.confirm(
          `Link IMDb ${candidate.imdbId} — ${candidate.title} (${
            candidate.year
          }) to "${row.title}" (${row.year})?\n\n${
            candidate.evidence === 'title-year-review'
              ? 'This is a MANUAL title/year candidate, not an official TMDb IMDb cross-reference. Confirm it is the SAME film.\n\n'
              : 'IMDb identity is independently cross-referenced by TMDb.\n\n'
          }TMDb remains primary. No Movie files, monitoring or profiles will change.`
        )
      ) {
        return;
      }

      setWorkingId(movieId);
      setMessage('');

      try {
        await fetchJson<
          unknown,
          {
            movieId: number;
            imdbId: string;
            verificationToken: string;
            searchTerm: string;
            confirm: boolean;
          }
        >({
          path: `${path}/confirm`,
          method: 'POST',
          headers: { 'X-Api-Key': window.MediaVision.apiKey },
          body: {
            movieId,
            imdbId: candidate.imdbId,
            verificationToken: candidate.verificationToken,
            searchTerm: term,
            confirm: true,
          },
        });

        setMessage(
          'Verified IMDb ID linked. TMDb remains primary; monitoring, profiles and files were not changed.'
        );
        setOptions((current) => {
          const next = { ...current };
          delete next[movieId];
          return next;
        });
        queue.refetch();
      } catch {
        setMessage(
          'IMDb link was not saved. Movie identity or provider evidence may have changed. Verify again.'
        );
        setOptions((current) => {
          const next = { ...current };
          delete next[movieId];
          return next;
        });
        setLookupFailed((current) => ({ ...current, [movieId]: true }));
      } finally {
        setWorkingId(0);
      }
    },
    [workingId, options, choices, searchTerms, lookupTerms, queue]
  );

  const changeSearch = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      const id = Number(event.currentTarget.dataset.movieId);
      const value = event.currentTarget.value;
      setSearchTerms((current) => ({ ...current, [id]: value }));
      setChoices((current) => ({ ...current, [id]: '' }));
      setOptions((current) => {
        const next = { ...current };
        delete next[id];
        return next;
      });
    },
    []
  );

  const changeChoice = useCallback(
    (event: React.ChangeEvent<HTMLSelectElement>) => {
      const id = Number(event.currentTarget.dataset.movieId);
      setChoices((current) => ({
        ...current,
        [id]: event.currentTarget.value,
      }));
    },
    []
  );

  const changeFilter = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      setFilter(event.currentTarget.value);
      setLimit(30);
    },
    []
  );

  const refresh = useCallback(() => {
    setOptions({});
    setChoices({});
    setLookupTerms({});
    setLookupFailed({});
    queue.refetch();
  }, [queue]);

  const onSaved = useCallback(() => {
    queue.refetch();
  }, [queue]);

  return (
    <PageContent title="Manage IMDb Titles">
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarBackButton fallback="/movies/import" />
        </PageToolbarSection>
      </PageToolbar>
      <PageContentBody>
        <div className={styles.heading}>
          <div>
            <h2 data-mv-heading="page">Manage IMDb Titles</h2>
            <Alert className={styles.explanation} kind={kinds.INFO}>
              <strong>What does Manage IMDb Titles do?</strong>
              <p>
                Find and review IMDb IDs for TMDb-managed Movies. Verified
                TMDb–IMDb links can be previewed and applied in batches;
                title-only suggestions require manual review. Enable Include
                linked IMDb titles to review existing links. Linking does
                not change primary metadata, monitoring, profiles or media
                files.
              </p>
            </Alert>
          </div>
        </div>
        <VerifiedImdbEnrichment manager="Movies" onSaved={onSaved} />
        <div className={styles.controls}>
          <label>
            Filter Movies
            <input
              type="search"
              placeholder="Movie title, year, IMDb or TMDb ID…"
              value={filter}
              onChange={changeFilter}
            />
          </label>
          <label className={styles.linkedToggle}>
            <input
              type="checkbox"
              checked={includeLinked}
              onChange={(event) =>
                setIncludeLinked(event.currentTarget.checked)
              }
            />
            Include linked IMDb titles
          </label>
          <button className="mv-neon-action" type="button" disabled={workingId > 0} onClick={refresh}>
            Refresh
          </button>
        </div>
        {message ? (
          <p role="status" className={styles.message}>
            {message}
          </p>
        ) : null}
        <p className={styles.summary}>
          <strong>{rows.length}</strong> TMDb-primary Movies{' '}
          {includeLinked ? 'including linked IDs' : 'needing IMDb IDs'}
        </p>
        {queue.isFetching && !queue.data ? <LoadingIndicator /> : null}
        {queue.isError ? (
          <Alert kind={kinds.DANGER}>
            Unable to load the Movie IMDb identity queue.
          </Alert>
        ) : null}
        <div className={styles.scroll}>
          <div className={styles.table}>
            <div className={styles.tableHeader}>
              <span>Current TMDb Movie</span>
              <span>Cross-provider check</span>
              <span>Verified IMDb title</span>
              <span>Action</span>
            </div>
            {visible.map((row) => {
              const linked = !!row.imdbId?.trim();
              const candidate = options[row.movieId]?.candidates.find(
                (item) => item.imdbId === choices[row.movieId]
              );
              const checked = options[row.movieId] !== undefined;
              const failed = lookupFailed[row.movieId];
              const busy = workingId === row.movieId;

              return (
                <div key={row.movieId} className={styles.tableRow}>
                  <div className={styles.seriesTitle}>
                    <strong>{row.title}</strong>
                    <small>
                      {row.year || '?'} · TMDb {row.tmdbId}
                      {linked ? ` · IMDb ${row.imdbId}` : ''}
                    </small>
                  </div>
                  <div className={styles.searchGroup}>
                    {linked ? (
                      <span>Already linked</span>
                    ) : (
                      <>
                        <input
                          type="search"
                          data-movie-id={row.movieId}
                          aria-label={`IMDb title search for ${row.title}`}
                          value={searchTerms[row.movieId] ?? row.title}
                          placeholder="Search IMDb title"
                          onChange={changeSearch}
                        />
                        <button className="mv-neon-action"
                          type="button"
                          aria-label={`Verify IMDb candidates for ${row.title}`}
                          disabled={workingId > 0}
                          onClick={() => verify(row.movieId)}
                        >
                          {busy ? 'Verifying…' : 'Search'}
                        </button>
                      </>
                    )}
                  </div>
                  <div className={styles.selection}>
                    {linked ? (
                      <span>Existing IMDb ID (read-only)</span>
                    ) : options[row.movieId]?.candidates.length ? (
                      <select
                        data-movie-id={row.movieId}
                        aria-label={`Select IMDb candidate for ${row.title}`}
                        value={choices[row.movieId] ?? ''}
                        disabled={workingId > 0}
                        onChange={changeChoice}
                      >
                        <option value="">Choose an IMDb match</option>
                        {options[row.movieId].candidates.map((item) => (
                          <option key={item.imdbId} value={item.imdbId}>
                            {item.title} ({item.year}) · {item.imdbId}
                            {item.evidence === 'tmdb-crosswalk'
                              ? ' · TMDb verified'
                              : ' · manual title/year review'}
                          </option>
                        ))}
                      </select>
                    ) : failed ? (
                      <span>Lookup unavailable — retry</span>
                    ) : checked ? (
                      <span>No safe IMDb candidates for this title/year</span>
                    ) : (
                      <span>Search to review matching titles</span>
                    )}
                  </div>
                  <div className={styles.actions}>
                    <button
                      type="button"
                      className={styles.primary + " mv-neon-action"}
                      aria-label={`Link verified IMDb ID for ${row.title}`}
                      disabled={
                        workingId > 0 ||
                        linked ||
                        !candidate ||
                        (searchTerms[row.movieId] ?? row.title).trim() !==
                          lookupTerms[row.movieId]
                      }
                      onClick={() => link(row.movieId)}
                    >
                      Link IMDb
                    </button>
                  </div>
                </div>
              );
            })}
            {!queue.isFetching && rows.length === 0 ? (
              <p className={styles.empty}>
                No TMDb-managed Movies match the current filter.
              </p>
            ) : null}
          </div>
        </div>
        {rows.length > limit ? (
          <button className="mv-neon-action"
            type="button"
            disabled={workingId > 0}
            onClick={() => setLimit((current) => current + 30)}
          >
            Show more Movies
          </button>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default MovieImdbTitleReviewPage;
