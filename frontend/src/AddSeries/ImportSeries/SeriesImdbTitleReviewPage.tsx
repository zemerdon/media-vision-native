import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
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
import {
  selectSeriesTitleReviewMatch,
  seriesTitleReviewHasLinkedId,
  seriesTitleReviewSearchTerm,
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
  const [includeLinked, setIncludeLinked] = useState(false);
  const [inViewIds, setInViewIds] = useState<number[]>([]);
  const scrollRef = useRef<HTMLDivElement>(null);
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
        (includeLinked || !seriesTitleReviewHasLinkedId(row, 'imdb')) &&
        (!term ||
          row.title.toLocaleLowerCase().includes(term) ||
          row.folderName.toLocaleLowerCase().includes(term) ||
          (row.imdbId ?? '').toLocaleLowerCase().includes(term) ||
          String(row.year).includes(term) ||
          String(row.tvdbId).includes(term))
    );
  }, [queue.data, filter, includeLinked]);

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

  // Show all missing IDs. Only search rows close to the scroll viewport.
  // Already-linked Series are never queried automatically, even if shown.
  useEffect(() => {
    const root = scrollRef.current;

    if (!root) {
      return;
    }

    if (typeof IntersectionObserver === 'undefined') {
      setInViewIds(rows.slice(0, 8).map((row) => row.seriesId));
      return;
    }

    const visibleIds = new Set<number>();
    const observer = new IntersectionObserver(
      (entries) => {
        entries.forEach((entry) => {
          const id = Number((entry.target as HTMLElement).dataset.reviewRowId);

          if (entry.isIntersecting) {
            visibleIds.add(id);
          } else {
            visibleIds.delete(id);
          }
        });
        setInViewIds(Array.from(visibleIds).slice(0, 20));
      },
      { root, rootMargin: '0px 0px 140px 0px' }
    );
    root.querySelectorAll('[data-review-row-id]').forEach((node) => {
      observer.observe(node);
    });
    return () => observer.disconnect();
  }, [rows]);

  useEffect(() => {
    let active = true;
    const upcoming = rows
      .filter(
        (row) =>
          inViewIds.includes(row.seriesId) &&
          !seriesTitleReviewHasLinkedId(row, 'imdb') &&
          options[row.seriesId] === undefined &&
          searchTerms[row.seriesId] === undefined &&
          !pending.current.has(row.seriesId)
      )
      .slice(0, 8);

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
  }, [rows, inViewIds, options, searchTerms, loadCandidates]);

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
    },
    []
  );
  const changeIncludeLinked = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      setIncludeLinked(event.currentTarget.checked);
    },
    []
  );
  const refresh = useCallback(() => {
    queue.refetch();
  }, [queue]);

  const onSaved = useCallback(() => {
    queue.refetch();
  }, [queue]);

  return (
    <PageContent title="Manage IMDb Titles">
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarBackButton fallback="/add/import" />
        </PageToolbarSection>
      </PageToolbar>
      <PageContentBody>
        <div className={styles.heading}>
          <div>
            <h2 data-mv-heading="page">Manage IMDb Titles</h2>
            <Alert className={styles.explanation} kind={kinds.INFO}>
              <strong>What does Manage IMDb Titles do?</strong>
              <p>
                Find and review IMDb IDs for existing Series. Verified
                TVDb–IMDb links can be previewed and applied in batches;
                title-only suggestions require manual review. Enable Include
                linked IMDb titles to review existing links. Linking does
                not change primary metadata, episode identities, monitoring
                or media files.
              </p>
            </Alert>
          </div>
        </div>
        <VerifiedImdbEnrichment manager="Series" onSaved={onSaved} />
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
          <label className={styles.linkedToggle}>
            <input
              type="checkbox"
              checked={includeLinked}
              onChange={changeIncludeLinked}
            />
            Include linked IMDb titles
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
          <strong>{rows.length}</strong> Series folders{' '}
          {includeLinked ? 'including linked IDs' : 'needing IMDb IDs'}
        </p>
        {queue.isFetching && !queue.data ? <LoadingIndicator /> : null}
        {queue.isError ? (
          <Alert kind={kinds.DANGER}>
            Unable to load the IMDb title queue.
          </Alert>
        ) : null}
        <div ref={scrollRef} className={styles.scroll}>
          <div className={styles.table}>
            <div className={styles.tableHeader}>
              <span>Series folder / current IMDb ID</span>
              <span>Search IMDb title</span>
              <span>Suggested IMDb match</span>
              <span>Action</span>
            </div>
            {rows.map((row) => {
              const search =
                searchTerms[row.seriesId] ??
                seriesTitleReviewSearchTerm(row.folderName);
              const currentSearch =
                search.trim() === (lookupTerms.current[row.seriesId] ?? '');
              const selection = options[row.seriesId]?.candidates.find(
                (candidate) => candidate.imdbId === choices[row.seriesId]
              );
              let emptyOption = seriesTitleReviewHasLinkedId(row, 'imdb')
                ? 'Search to review existing link…'
                : 'Searching IMDb…';

              if (failed[row.seriesId]) {
                emptyOption = 'Lookup failed — retry';
              } else if (options[row.seriesId]) {
                emptyOption = 'Choose an IMDb title…';
              }

              return (
                <div
                  key={row.seriesId}
                  data-review-row-id={row.seriesId}
                  className={styles.tableRow}
                >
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
                    <button className="mv-neon-action"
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
                            {candidate.imdbId}
                          </option>
                        )
                      )}
                    </select>
                  </div>
                  <div className={styles.actions}>
                    <button className="mv-neon-action"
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
        {!queue.isFetching && rows.length === 0 ? (
          <p className={styles.empty}>
            {includeLinked
              ? 'No Series folders match this filter.'
              : 'No Series folders need an IMDb ID.'}
          </p>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default SeriesImdbTitleReviewPage;
