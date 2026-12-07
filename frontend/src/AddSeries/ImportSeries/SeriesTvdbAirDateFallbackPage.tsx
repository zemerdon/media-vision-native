import { useQueryClient } from '@tanstack/react-query';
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
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { kinds } from 'Helpers/Props';
import styles from './SeriesTvdbAirDateFallbackPage.css';

const API = '/series/tvdb-airdate-fallback';
const API_ROOT = '/api/v3';

interface Summary {
  seriesId: number;
  seriesTitle: string;
  imdbId: string;
  missingDateEpisodes: number;
}

interface TvdbChoice {
  tvdbEpisodeId: number;
  seasonNumber: number;
  episodeNumber: number;
  title: string;
  airDate: string;
  verificationToken: string;
}

interface Candidate {
  episodeId: number;
  seasonNumber: number;
  episodeNumber: number;
  imdbEpisodeId: string;
  imdbTitle: string;
  tvdbTitle: string;
  tvdbEpisodeId: number;
  airDate: string;
  status: 'verified' | 'review' | 'unmatched';
  reason: string;
  verificationToken?: string;
  candidates: TvdbChoice[];
}

interface Preview {
  seriesId: number;
  seriesTitle: string;
  imdbId: string;
  tvdbId: number;
  blockers: string[];
  episodes: Candidate[];
  verified: number;
  review: number;
  unmatched: number;
}

interface History {
  id: number;
  episodeId: number;
  seasonNumber: number;
  episodeNumber: number;
  airDate: string;
  decision: 'approved' | 'auto-approved' | 'undone';
  updatedAtUtc: string;
}

interface Request {
  seriesId: number;
  episodeId: number;
  confirm: boolean;
  verificationToken?: string;
  tvdbEpisodeId?: number;
}

interface SyncResult {
  updated: number;
}

interface Pending {
  row: History;
}

function SeriesTvdbAirDateFallbackPage() {
  const queryClient = useQueryClient();
  const [previewId, setPreviewId] = useState(0);
  const [filter, setFilter] = useState('');
  const [jumpTarget, setJumpTarget] = useState<'preview' | 'history' | null>(
    null
  );
  const previewSectionRef = useRef<HTMLElement>(null);
  const historySectionRef = useRef<HTMLElement>(null);
  const [pending, setPending] = useState<Pending | null>(null);
  const [selectedChoices, setSelectedChoices] = useState<
    Record<number, number>
  >({});
  const [message, setMessage] = useState('');

  const summary = useApiQuery<Summary[]>({
    path: API,
    apiRoot: API_ROOT,
    queryOptions: { staleTime: 0 },
  });
  const preview = useApiQuery<Preview>({
    path: `${API}/preview`,
    apiRoot: API_ROOT,
    queryParams: { seriesId: previewId },
    queryOptions: { enabled: previewId > 0, staleTime: 0 },
  });
  const history = useApiQuery<History[]>({
    path: `${API}/history`,
    apiRoot: API_ROOT,
    queryParams: { seriesId: previewId },
    queryOptions: { enabled: previewId > 0, staleTime: 0 },
  });

  const refresh = useCallback(() => {
    for (const path of [API, `${API}/preview`, `${API}/history`]) {
      queryClient.invalidateQueries({ queryKey: [API_ROOT, path] });
    }

    queryClient.invalidateQueries({
      queryKey: [API_ROOT, `${API}/status`],
    });

    queryClient.invalidateQueries({ queryKey: ['/episode'] });
    queryClient.invalidateQueries({ queryKey: ['/series'] });
  }, [queryClient]);

  const mutationOptions = {
    onSuccess: () => {
      setPending(null);
      setMessage(
        'The episode air-date decision was saved. Preview and history refreshed.'
      );
      refresh();
    },
  };
  const apply = useApiMutation<unknown, Request>({
    path: `${API}/apply`,
    apiRoot: API_ROOT,
    method: 'POST',
    mutationOptions,
  });
  const undo = useApiMutation<unknown, Request>({
    path: `${API}/undo`,
    apiRoot: API_ROOT,
    method: 'POST',
    mutationOptions,
  });
  const syncVerified = useApiMutation<SyncResult, { seriesId: number }>({
    path: `${API}/sync-verified`,
    apiRoot: API_ROOT,
    method: 'POST',
    mutationOptions: {
      onSuccess: (result) => {
        if (result.updated > 0) {
          setMessage(
            `${result.updated} matching episode dates were inherited automatically. Only unresolved titles need review.`
          );
        }

        refresh();
      },
    },
  });

  const refreshQueue = useCallback(() => {
    summary.refetch();
  }, [summary]);

  const changeFilter = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      setFilter(event.currentTarget.value);
    },
    []
  );

  const cancelPending = useCallback(() => setPending(null), []);
  const changeChoice = useCallback(
    (event: React.ChangeEvent<HTMLSelectElement>) => {
      const episodeId = Number(event.currentTarget.dataset.episodeId);
      const chosenId = Number(event.currentTarget.value);

      if (episodeId > 0) {
        setSelectedChoices((currentChoices) => ({
          ...currentChoices,
          [episodeId]: chosenId,
        }));
      }
    },
    []
  );

  const list = useMemo(() => summary.data ?? [], [summary.data]);
  const visibleList = useMemo(() => {
    const text = filter.trim().toLocaleLowerCase();

    return text
      ? list.filter(
          (item) =>
            item.seriesTitle.toLocaleLowerCase().includes(text) ||
            item.imdbId.toLocaleLowerCase().includes(text)
        )
      : list;
  }, [list, filter]);
  const current = previewId > 0 ? preview.data : undefined;
  const needsReview = useMemo(
    () => (current?.episodes ?? []).filter((row) => row.status !== 'verified'),
    [current]
  );
  const working = apply.isPending || undo.isPending || syncVerified.isPending;

  // A row's action menu opens the existing review/history workspace below
  // the compact queue, never an expandable Series row.
  const selectRowAction = useCallback(
    (event: React.ChangeEvent<HTMLSelectElement>) => {
      const seriesId = Number(event.currentTarget.dataset.seriesId);
      const action = event.currentTarget.value;
      event.currentTarget.value = '';

      if (!seriesId || !action || working) {
        return;
      }

      setPending(null);
      setSelectedChoices({});
      setMessage('');
      setJumpTarget(action === 'history' ? 'history' : 'preview');

      if (previewId === seriesId) {
        preview.refetch();
        history.refetch();
      } else {
        setPreviewId(seriesId);
      }

      // Automatic refresh already inherits verified dates on the IMDb
      // metadata path. This targeted POST also backfills older imports.
      // Queue GET and preview GET remain strictly read-only.
      if (action === 'preview') {
        syncVerified.mutate({ seriesId });
      }
    },
    [working, previewId, preview, history, syncVerified]
  );

  useEffect(() => {
    if (
      !jumpTarget ||
      !current ||
      current.seriesId !== previewId ||
      preview.isFetching ||
      (jumpTarget === 'history' && history.isFetching)
    ) {
      return;
    }

    const target =
      jumpTarget === 'history'
        ? historySectionRef.current
        : previewSectionRef.current;

    target?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    setJumpTarget(null);
  }, [jumpTarget, current, previewId, preview.isFetching, history.isFetching]);

  // History is newest first; only the latest approved decision can be undone.
  const reversible = useMemo(() => {
    const latest = new Map<number, History>();

    for (const item of history.data ?? []) {
      if (!latest.has(item.episodeId)) {
        latest.set(item.episodeId, item);
      }
    }

    return Array.from(latest.values()).filter(
      (item) =>
        item.decision === 'approved' || item.decision === 'auto-approved'
    );
  }, [history.data]);

  const approveEpisode = useCallback(
    (event: React.MouseEvent<HTMLButtonElement>) => {
      if (!current || working) {
        return;
      }

      const episodeId = Number(event.currentTarget.dataset.episodeId);
      const row = current.episodes.find((item) => item.episodeId === episodeId);
      const tvdbEpisodeId = selectedChoices[episodeId] || 0;
      const chosen = row?.candidates?.find(
        (item) => item.tvdbEpisodeId === tvdbEpisodeId
      );

      if (row?.status !== 'verified' && chosen?.verificationToken) {
        apply.mutate({
          seriesId: current.seriesId,
          episodeId,
          tvdbEpisodeId,
          confirm: true,
          verificationToken: chosen.verificationToken,
        });
      }
    },
    [current, working, selectedChoices, apply]
  );

  const undoDate = useCallback(
    (event: React.MouseEvent<HTMLButtonElement>) => {
      const historyId = Number(event.currentTarget.dataset.historyId);
      const entry = history.data?.find((item) => item.id === historyId);

      if (entry) {
        setPending({ row: entry });
      }
    },
    [history.data]
  );

  const confirmUndo = useCallback(() => {
    if (!pending || !current || working) {
      return;
    }

    undo.mutate({
      seriesId: current.seriesId,
      episodeId: pending.row.episodeId,
      confirm: true,
    });
  }, [pending, current, working, undo]);

  const error =
    summary.error ||
    preview.error ||
    history.error ||
    apply.error ||
    undo.error ||
    syncVerified.error;

  return (
    <PageContent title="IMDb episode air-date fallback">
      <PageContentBody>
        <section className={styles.intro}>
          <div>
            <h2 data-mv-heading="page">Manage TVDb Date Fallback</h2>
            <p>
              IMDb remains the Series metadata authority. Only missing episode
              air dates are inherited automatically when IMDb and TVDb episode
              titles agree. Only disagreements need your selection. Existing
              dates, IDs, numbering and files remain unchanged.
            </p>
          </div>
          <Link className={styles.backLink} to="/add/import">
            Back to Library Import
          </Link>
        </section>

        {error ? (
          <Alert kind={kinds.DANGER}>
            The sync or review failed. No partial date updates were saved. Check
            the current episode evidence before trying again.
          </Alert>
        ) : null}
        {message ? <Alert kind={kinds.INFO}>{message}</Alert> : null}

        <section
          className={styles.panel}
          aria-label="IMDb Series missing dates"
        >
          <div className={styles.panelHead}>
            <strong>IMDb Series missing episode dates</strong>
            <span>{list.length.toLocaleString()} Series</span>
          </div>
          <p className={styles.helper}>
            Matching titles inherit their missing dates automatically during
            IMDb refresh and when opening a Series here. Review only title
            disagreements and unresolved episodes; IMDb stays the owner.
          </p>
          <div className={styles.queueToolbar}>
            <label className={styles.queueFilter}>
              <span>Filter Series</span>
              <input
                type="search"
                placeholder="Filter by title or IMDb ID"
                value={filter}
                onChange={changeFilter}
              />
            </label>
            <button
              type="button"
              disabled={working || summary.isFetching}
              onClick={refreshQueue}
            >
              Refresh queue
            </button>
          </div>
          {summary.isFetching ? <LoadingIndicator /> : null}
          {!summary.isFetching && list.length === 0 ? (
            <p className={styles.helper}>
              No IMDb-owned Series need air dates.
            </p>
          ) : null}
          {list.length > 0 ? (
            <>
              <div
                className={styles.queueList}
                aria-label="IMDb Series date fallback queue"
              >
                <div className={styles.queueHeader} aria-hidden="true">
                  <span>Series</span>
                  <span>Missing dates</span>
                  <span>Actions</span>
                </div>
                {visibleList.map((item) => (
                  <div
                    key={item.seriesId}
                    className={
                      previewId === item.seriesId
                        ? styles.queueRowSelected
                        : styles.queueRow
                    }
                    data-series-row={item.seriesId}
                  >
                    <div className={styles.queueTitle} title={item.seriesTitle}>
                      <strong>{item.seriesTitle}</strong>
                      <small>{item.imdbId}</small>
                    </div>
                    <span className={styles.queueMissing}>
                      {item.missingDateEpisodes.toLocaleString()}
                    </span>
                    <select
                      className={styles.queueAction}
                      defaultValue=""
                      data-series-id={item.seriesId}
                      aria-label={`Actions for ${item.seriesTitle}`}
                      disabled={working}
                      onChange={selectRowAction}
                    >
                      <option value="">Actions…</option>
                      <option value="preview">Review mismatched titles</option>
                      <option value="history">Approval history</option>
                    </select>
                  </div>
                ))}
              </div>
              {visibleList.length === 0 ? (
                <p className={styles.helper}>No Series match your filter.</p>
              ) : null}
              <p className={styles.helper}>
                Showing {visibleList.length.toLocaleString()} of{' '}
                {list.length.toLocaleString()} Series
              </p>
            </>
          ) : null}
        </section>

        {current ? (
          <section
            ref={previewSectionRef}
            className={styles.panel}
            aria-label="TVDb date preview"
          >
            <div className={styles.panelHead}>
              <strong>{current.seriesTitle} · Titles requiring review</strong>
              <span>
                {current.review} different · {current.unmatched} unresolved
                {syncVerified.isPending ? ' · Syncing matching dates…' : ''}
              </span>
            </div>
            {current.blockers.map((blocker, index) => (
              <Alert key={index} kind={kinds.WARNING}>
                {blocker}
              </Alert>
            ))}
            <p className={styles.helper}>
              If the proposed TVDb title is correct, select it from the dropdown
              and apply its date. For reordered episodes, choose another TVDb
              title from the same season. No date changes until you select an
              unresolved episode's candidate.
            </p>
            {syncVerified.isPending ? <LoadingIndicator /> : null}
            <div
              className={styles.reviewList}
              aria-label="IMDb and TVDb titles needing review"
            >
              <div className={styles.reviewHeader} aria-hidden="true">
                <span>IMDb episode</span>
                <span>Proposed TVDb title</span>
                <span>Choose TVDb match</span>
                <span>Action</span>
              </div>
              {needsReview.map((row) => {
                const proposal = row.candidates?.[0];
                const chosenId = selectedChoices[row.episodeId] || 0;
                const choice = row.candidates?.find(
                  (item) => item.tvdbEpisodeId === chosenId
                );

                return (
                  <div
                    key={row.episodeId || row.imdbEpisodeId}
                    className={styles.reviewRow}
                    data-episode-review={row.episodeId}
                  >
                    <div className={styles.reviewTitle} title={row.imdbTitle}>
                      <strong>
                        S{String(row.seasonNumber).padStart(2, '0')}E
                        {String(row.episodeNumber).padStart(2, '0')}
                        {' · '}
                        {row.imdbTitle || 'IMDb title unavailable'}
                      </strong>
                    </div>
                    <div
                      className={styles.reviewTitle}
                      title={proposal?.title || row.tvdbTitle}
                    >
                      {proposal?.title || row.tvdbTitle || 'No TVDb proposal'}
                      <small>
                        {proposal?.airDate || row.airDate || 'No date'}
                      </small>
                    </div>
                    <select
                      className={styles.reviewSelect}
                      data-episode-id={row.episodeId}
                      aria-label={`TVDb episode for IMDb S${row.seasonNumber}E${row.episodeNumber}`}
                      value={String(chosenId || '')}
                      disabled={working || !row.candidates?.length}
                      onChange={changeChoice}
                    >
                      <option value="">Select TVDb title…</option>
                      {(row.candidates ?? []).map((item) => (
                        <option
                          key={item.tvdbEpisodeId}
                          value={item.tvdbEpisodeId}
                        >
                          S{item.seasonNumber}E{item.episodeNumber}
                          {' · '}
                          {item.title}
                          {' · '}
                          {item.airDate}
                        </option>
                      ))}
                    </select>
                    <button
                      type="button"
                      disabled={working || !choice?.verificationToken}
                      data-episode-id={row.episodeId}
                      onClick={approveEpisode}
                    >
                      Apply date
                    </button>
                  </div>
                );
              })}
            </div>
            {needsReview.length === 0 ? (
              <p className={styles.helper}>
                No episode titles need manual review.
              </p>
            ) : null}
          </section>
        ) : null}

        {previewId > 0 ? (
          <section
            ref={historySectionRef}
            className={styles.panel}
            aria-label="Air-date approval history"
          >
            <div className={styles.panelHead}>
              <strong>Approval history and undo</strong>
              <span>{history.data?.length ?? 0} entries</span>
            </div>
            <div className={styles.historyScroll}>
              {(history.data ?? []).map((entry) => (
                <div key={entry.id} className={styles.historyRow}>
                  <span>
                    S{String(entry.seasonNumber).padStart(2, '0')}E
                    {String(entry.episodeNumber).padStart(2, '0')}
                    {' · '}
                    {entry.airDate} · {entry.decision}
                  </span>
                  <span>{new Date(entry.updatedAtUtc).toLocaleString()}</span>
                  {reversible.some((item) => item.id === entry.id) ? (
                    <button
                      disabled={working}
                      type="button"
                      data-history-id={entry.id}
                      onClick={undoDate}
                    >
                      Undo date
                    </button>
                  ) : null}
                </div>
              ))}
            </div>
            {history.isFetching ? <LoadingIndicator /> : null}
          </section>
        ) : null}

        {pending && current ? (
          <section
            role="dialog"
            aria-label="Confirm TVDb date decision"
            className={styles.confirmPanel}
          >
            <h3>Undo this inherited date?</h3>
            <p>
              Remove only the date originally saved by TVDb fallback.
              Operator-edited dates or changed episode identities cannot be
              undone.
            </p>
            <div className={styles.actions}>
              <button type="button" disabled={working} onClick={cancelPending}>
                Cancel
              </button>
              <button
                type="button"
                className={styles.primaryButton}
                disabled={working}
                onClick={confirmUndo}
              >
                {working ? 'Saving…' : 'Confirm undo'}
              </button>
            </div>
          </section>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default SeriesTvdbAirDateFallbackPage;
