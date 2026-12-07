import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import Alert from 'Components/Alert';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarBackButton from 'Components/Page/Toolbar/PageToolbarBackButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { kinds } from 'Helpers/Props';
import fetchJson, { urlBase } from 'Utilities/Fetch/fetchJson';
import {
  selectSeriesTitleReviewMatch,
  seriesTitleReviewHasLinkedId,
  seriesTitleReviewSearchTerm,
  seriesTitleReviewTitlesAgree,
} from './selectSeriesTitleReviewMatch';
import styles from './SeriesMetadataTitleReviewPage.css';

import 'Components/NeonAction.css';

const apiRoot = '/api/v3';
const api = '/series/tvdb-artwork-title-review';
const path = urlBase + apiRoot + api;

interface Row {
  seriesId: number;
  title: string;
  folderName: string;
  year: number;
  imdbId: string;
  tvdbId: number;
  metadataSource: string;
}
interface Candidate {
  tvdbId: number;
  imdbId: string;
  title: string;
  year: number;
  confidence: 'verified' | 'perfect' | 'suggested';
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
  const [includeLinked, setIncludeLinked] = useState(false);
  const [inViewIds, setInViewIds] = useState<number[]>([]);
  const scrollRef = useRef<HTMLDivElement>(null);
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
        (includeLinked || !seriesTitleReviewHasLinkedId(row, 'tvdb')) &&
        (!term ||
          row.title.toLocaleLowerCase().includes(term) ||
          row.folderName.toLocaleLowerCase().includes(term) ||
          String(row.tvdbId).includes(term) ||
          String(row.year).includes(term) ||
          (row.imdbId ?? '').toLocaleLowerCase().includes(term))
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
              'tvdb'
            )
          : undefined;
        // The Library Import diagnostic proposes a match for review only.
        setChoices((current) => ({
          ...current,
          [id]: best?.tvdbId ?? 0,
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
          !seriesTitleReviewHasLinkedId(row, 'tvdb') &&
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
      const term = (
        searchTerms[id] ?? seriesTitleReviewSearchTerm(row?.folderName ?? '')
      ).trim();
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
      const search = (
        searchTerms[id] ?? seriesTitleReviewSearchTerm(row?.folderName ?? '')
      ).trim();

      if (applying || !selected || !row || search !== lookupTerms.current[id]) {
        return;
      }

      const replaceExisting = !!row.tvdbId && row.tvdbId !== selected.tvdbId;

      if (replaceExisting && row.metadataSource === 'tvdb') {
        setMessage(
          'This TVDb ID owns the Series episode identities. Use the protected Fix Match workflow to correct a primary ID.'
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
          `Confirm TVDb match for folder "${
            row.folderName
          }"?\n\nCurrent TVDb: ${row.tvdbId || 'none'}\nSelected TVDb: ${
            selected.tvdbId
          } — ${selected.title} (${
            selected.year || '?'
          })\n\nThis only changes the linked TVDb ID. It cannot replace a primary identity.`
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
            tvdbId: number;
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
            tvdbId: selected.tvdbId,
            searchTerm: lookupTerms.current[id],
            verificationToken: selected.verificationToken,
            confirm: true,
            replaceExisting,
            confirmDifferentTitle,
          },
        });
        setMessage(
          'TVDb identity confirmed. The primary metadata provider, episodes and files were not changed. Refresh the Series to retrieve TVDb artwork when configured.'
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

  // Bulk applies only existing, explicitly selected and server-token-verified
  // matches. Never bulk-search linked IDs or weaken individual Apply guards.
  const applyAll = useCallback(async () => {
    if (applying !== 0) return;
    let skipped = 0;
    const eligible = rows.flatMap((row) => {
      const id = row.seriesId;
      const candidate = options[id]?.candidates.find(
        (item) => item.tvdbId === choices[id] && !!item.verificationToken
      );
      const search = (
        searchTerms[id] ?? seriesTitleReviewSearchTerm(row.folderName)
      ).trim();
      const matchesSearch = search === lookupTerms.current[id];
      const linked = seriesTitleReviewHasLinkedId(row, 'tvdb');
      const trusted =
        candidate?.confidence === 'verified' ||
        candidate?.confidence === 'perfect';
      const safeTitle =
        !!candidate &&
        seriesTitleReviewTitlesAgree(row.folderName, candidate.title);

      if (
        !candidate ||
        linked ||
        !trusted ||
        !safeTitle ||
        !matchesSearch ||
        failed[id]
      ) {
        skipped += 1;
        return [];
      }

      return [{ row, candidate, search }];
    });

    if (!eligible.length) {
      setMessage(
        `Applied 0 · Skipped ${skipped} · Failed 0. Select verified, same-title matches before applying.`
      );
      return;
    }

    if (
      !window.confirm(
        `Apply ${eligible.length} selected, verified TVDb links? ${skipped} missing, unverified, conflicting or already-linked rows will be skipped. ` +
          `Each link is revalidated by the server before saving.`
      )
    )
      return;

    setApplying(-1);
    setMessage('Applying verified TVDb links…');
    let applied = 0;
    let failedCount = 0;
    const failedIds: number[] = [];

    for (const { row, candidate, search } of eligible) {
      try {
        await fetchJson<
          unknown,
          {
            seriesId: number;
            tvdbId: number;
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
            seriesId: row.seriesId,
            tvdbId: candidate.tvdbId,
            searchTerm: search,
            verificationToken: candidate.verificationToken,
            confirm: true,
            replaceExisting: false,
            confirmDifferentTitle: false,
          },
        });
        applied += 1;
      } catch {
        failedCount += 1;
        failedIds.push(row.seriesId);
      }
    }

    if (failedIds.length) {
      setFailed((current) => ({
        ...current,
        ...Object.fromEntries(failedIds.map((id) => [id, true])),
      }));
    }

    setMessage(
      `Applied ${applied} · Skipped ${skipped} · Failed ${failedCount}. Missing/conflicting identities were left unchanged.`
    );
    await queue.refetch();
    setApplying(0);
  }, [applying, rows, options, choices, searchTerms, failed, queue]);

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

  return (
    <PageContent title="Manage TVDb Titles">
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarBackButton fallback="/add/import" />
        </PageToolbarSection>
      </PageToolbar>
      <PageContentBody>
        <div className={styles.heading}>
          <div>
            <h2 data-mv-heading="page">Manage TVDb Titles</h2>
            <Alert className={styles.explanation} kind={kinds.INFO}>
              <strong>What does Manage TVDb Titles do?</strong>
              <p>
                Find and review TVDb IDs for existing Series, including IMDb-managed
                Series that need a TVDb link for artwork. Search for the correct
                title, review its match and explicitly apply the link. Enable
                Include linked TVDb titles to review existing links. This does not
                change the primary metadata source, episode identities, monitoring
                or media files.
              </p>
            </Alert>
          </div>
        </div>
        <div className={styles.controls}>
          <label>
            Filter Series
            <input
              type="search"
              value={filter}
              placeholder="Folder, title, TVDb/IMDb ID or year…"
              onChange={changeFilter}
            />
          </label>
          <label className={styles.linkedToggle}>
            <input
              type="checkbox"
              checked={includeLinked}
              onChange={changeIncludeLinked}
            />
            Include linked TVDb titles
          </label>
          <button
            type="button"
            className="mv-neon-action"
            disabled={applying !== 0 || !rows.length}
            onClick={applyAll}
          >
            {applying === -1 ? 'Applying All…' : 'Apply All'}
          </button>
          <button className="mv-neon-action" type="button" disabled={applying !== 0} onClick={refresh}>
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
          {includeLinked ? 'including linked IDs' : 'needing TVDb IDs'}
        </p>
        {queue.isFetching && !queue.data ? <LoadingIndicator /> : null}
        {queue.isError ? (
          <Alert kind={kinds.DANGER}>
            Unable to load the TVDb artwork link queue.
          </Alert>
        ) : null}
        <div ref={scrollRef} className={styles.scroll}>
          <div className={styles.table}>
            <div className={styles.tableHeader}>
              <span>Series folder / current TVDb ID</span>
              <span>Search TVDb title</span>
              <span>Suggested TVDb match</span>
              <span>Action</span>
            </div>
            {rows.map((row) => {
              const search =
                searchTerms[row.seriesId] ??
                seriesTitleReviewSearchTerm(row.folderName);
              const currentSearch =
                search.trim() === (lookupTerms.current[row.seriesId] ?? '');
              const selection = options[row.seriesId]?.candidates.find(
                (candidate) => candidate.tvdbId === choices[row.seriesId]
              );
              let emptyOption = seriesTitleReviewHasLinkedId(row, 'tvdb')
                ? 'Search to review existing link…'
                : 'Searching TVDb…';

              if (failed[row.seriesId]) {
                emptyOption = 'Lookup failed — retry';
              } else if (options[row.seriesId]) {
                emptyOption = 'Choose a TVDb title…';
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
                      Current TVDb: {row.tvdbId || 'Missing'} · IMDb{' '}
                      {row.imdbId || '—'} · {row.metadataSource.toUpperCase()}{' '}
                      primary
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
                    <button className="mv-neon-action"
                      type="button"
                      data-series-id={row.seriesId}
                      disabled={applying !== 0}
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
                    <button className="mv-neon-action"
                      type="button"
                      data-series-id={row.seriesId}
                      disabled={
                        applying !== 0 ||
                        !selection ||
                        !currentSearch ||
                        (row.metadataSource === 'tvdb' &&
                          !!row.tvdbId &&
                          row.tvdbId !== selection.tvdbId)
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
              : 'No Series folders need a TVDb ID.'}
          </p>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default SeriesTvdbArtworkTitleReviewPage;
