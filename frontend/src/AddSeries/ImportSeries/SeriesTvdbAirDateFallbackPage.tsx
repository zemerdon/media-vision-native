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
  decision: 'approved' | 'undone';
  updatedAtUtc: string;
}

interface Request {
  seriesId: number;
  episodeId: number;
  confirm: boolean;
  verificationToken?: string;
}

interface Pending {
  action: 'apply' | 'undo';
  row: Candidate | History;
}

interface BulkRequest {
  seriesId: number;
  confirm: boolean;
  approvals: { episodeId: number; verificationToken: string }[];
}

interface BulkResult {
  updated: number;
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
  const [pendingBulk, setPendingBulk] = useState(false);
  const [showVerified, setShowVerified] = useState(false);
  const [showUnmatched, setShowUnmatched] = useState(false);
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
  const bulkApply = useApiMutation<BulkResult, BulkRequest>({
    path: `${API}/apply-verified`,
    apiRoot: API_ROOT,
    method: 'POST',
    mutationOptions: {
      onSuccess: (result) => {
        setPendingBulk(false);
        setMessage(
          `${result.updated} verified episode dates applied. Review and unmatched entries were not changed.`
        );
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
  const cancelBulk = useCallback(() => setPendingBulk(false), []);
  const openBulk = useCallback(() => {
    setPending(null);
    setPendingBulk(true);
    setMessage('');
  }, []);
  const changeShowVerified = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      setShowVerified(event.currentTarget.checked);
    },
    []
  );
  const changeShowUnmatched = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      setShowUnmatched(event.currentTarget.checked);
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
  const verifiedCandidates = useMemo(
    () =>
      (current?.episodes ?? []).filter(
        (row) =>
          row.status === 'verified' &&
          row.episodeId > 0 &&
          Boolean(row.airDate) &&
          Boolean(row.verificationToken)
      ),
    [current]
  );
  const reviewCandidates = useMemo(
    () =>
      (current?.episodes ?? []).filter(
        (row) =>
          row.status === 'review' ||
          (showVerified && row.status === 'verified') ||
          (showUnmatched && row.status === 'unmatched')
      ),
    [current, showVerified, showUnmatched]
  );
  const working = apply.isPending || undo.isPending || bulkApply.isPending;
  const bulkEligible =
    Boolean(current) &&
    current?.blockers.length === 0 &&
    current?.verified === verifiedCandidates.length &&
    verifiedCandidates.length > 0 &&
    verifiedCandidates.length <= 500 &&
    !preview.isFetching;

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
      setPendingBulk(false);
      setShowVerified(false);
      setShowUnmatched(false);
      setMessage('');
      setJumpTarget(action === 'history' ? 'history' : 'preview');

      if (previewId === seriesId) {
        preview.refetch();
        history.refetch();
      } else {
        setPreviewId(seriesId);
      }
    },
    [working, previewId, preview, history]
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
      (item) => item.decision === 'approved'
    );
  }, [history.data]);

  const approveEpisode = useCallback(
    (event: React.MouseEvent<HTMLButtonElement>) => {
      const episodeId = Number(event.currentTarget.dataset.episodeId);
      const candidate = current?.episodes.find(
        (item) => item.episodeId === episodeId
      );

      if (candidate) {
        setPending({ action: 'apply', row: candidate });
      }
    },
    [current]
  );

  const undoDate = useCallback(
    (event: React.MouseEvent<HTMLButtonElement>) => {
      const historyId = Number(event.currentTarget.dataset.historyId);
      const entry = history.data?.find((item) => item.id === historyId);

      if (entry) {
        setPending({ action: 'undo', row: entry });
      }
    },
    [history.data]
  );

  const confirmBulk = useCallback(() => {
    if (!current || !pendingBulk || working || !bulkEligible) {
      return;
    }

    bulkApply.mutate({
      seriesId: current.seriesId,
      confirm: true,
      approvals: verifiedCandidates.map((row) => ({
        episodeId: row.episodeId,
        verificationToken: row.verificationToken!,
      })),
    });
  }, [
    current,
    pendingBulk,
    working,
    bulkEligible,
    verifiedCandidates,
    bulkApply,
  ]);

  const confirm = useCallback(() => {
    if (!pending || !current || working) {
      return;
    }

    const request: Request = {
      seriesId: current.seriesId,
      episodeId: pending.row.episodeId,
      confirm: true,
    };

    if (pending.action === 'apply') {
      const candidate = pending.row as Candidate;

      if (!candidate.verificationToken || !candidate.airDate) {
        return;
      }

      apply.mutate({
        ...request,
        verificationToken: candidate.verificationToken,
      });
    } else {
      undo.mutate(request);
    }
  }, [pending, current, working, apply, undo]);

  const error =
    summary.error ||
    preview.error ||
    history.error ||
    apply.error ||
    undo.error ||
    bulkApply.error;

  return (
    <PageContent title="IMDb episode air-date fallback">
      <PageContentBody>
        <section className={styles.intro}>
          <div>
            <h2>Manage TVDb Date Fallback</h2>
            <p>
              IMDb remains the Series metadata authority. Only missing episode
              air dates may be borrowed from independently verified TVDb
              matches. Existing dates, episode IDs, monitoring, numbering and
              media files are never replaced.
            </p>
          </div>
          <Link className={styles.backLink} to="/add/import">
            Back to Library Import
          </Link>
        </section>

        {error ? (
          <Alert kind={kinds.DANGER}>
            The request failed. No episode dates were changed by this page
            unless an approval was successfully saved.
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
            Each IMDb Series has a single Library Import-style row. Use its
            Actions menu to preview TVDb dates or review approval history.
            Viewing either does not change metadata.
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
                      <option value="preview">Preview TVDb dates</option>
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
              <strong>{current.seriesTitle} · TVDb date candidates</strong>
              <span>
                {current.verified} verified · {current.review} review ·{' '}
                {current.unmatched} unmatched
              </span>
            </div>
            {current.blockers.map((blocker, index) => (
              <Alert key={index} kind={kinds.WARNING}>
                {blocker}
              </Alert>
            ))}
            <p className={styles.helper}>
              Only episodes needing manual review are shown by default. Verified
              matches are not yet saved; Verify all applies only those
              independently verified dates after confirmation. Unmatched
              episodes cannot be approved without new evidence.
            </p>
            <div className={styles.previewToolbar}>
              <div className={styles.previewToggles}>
                <label className={styles.previewToggle}>
                  <input
                    type="checkbox"
                    checked={showVerified}
                    onChange={changeShowVerified}
                  />
                  Show verified ({current.verified})
                </label>
                <label className={styles.previewToggle}>
                  <input
                    type="checkbox"
                    checked={showUnmatched}
                    onChange={changeShowUnmatched}
                  />
                  Show unmatched ({current.unmatched})
                </label>
              </div>
              <button
                type="button"
                className={styles.primaryButton}
                disabled={working || !bulkEligible}
                onClick={openBulk}
              >
                Verify all ({current.verified})
              </button>
            </div>
            {current.verified > 500 ? (
              <p className={styles.helper}>
                This Series exceeds the 500-date batch limit; apply a smaller
                verified set individually.
              </p>
            ) : null}
            <div className={styles.tableScroll}>
              <table className={styles.table}>
                <thead>
                  <tr>
                    <th>Episode</th>
                    <th>IMDb / TVDb title</th>
                    <th>Suggested date</th>
                    <th>Evidence</th>
                    <th>Action</th>
                  </tr>
                </thead>
                <tbody>
                  {reviewCandidates.map((row) => (
                    <tr key={row.episodeId || row.imdbEpisodeId}>
                      <td>
                        S{String(row.seasonNumber).padStart(2, '0')}E
                        {String(row.episodeNumber).padStart(2, '0')}
                      </td>
                      <td>
                        <strong>{row.imdbTitle || 'Unknown'}</strong>
                        <small>
                          {row.tvdbTitle || 'TVDb match unavailable'}
                        </small>
                      </td>
                      <td>{row.airDate || '—'}</td>
                      <td>
                        <span
                          className={
                            row.status === 'verified'
                              ? styles.verified
                              : styles.review
                          }
                        >
                          {row.status}
                        </span>
                        <small>{row.reason}</small>
                      </td>
                      <td>
                        <button
                          type="button"
                          disabled={
                            working ||
                            !row.episodeId ||
                            !row.airDate ||
                            !row.verificationToken ||
                            row.status === 'unmatched'
                          }
                          data-episode-id={row.episodeId}
                          onClick={approveEpisode}
                        >
                          {row.status === 'verified' ? (
                            'Apply verified date'
                          ) : (
                            <>Review &amp; approve</>
                          )}
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {reviewCandidates.length === 0 ? (
              <p className={styles.helper}>
                {current.review === 0
                  ? 'No episodes require manual review.'
                  : 'No episodes match the selected visibility filters.'}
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

        {pendingBulk && current ? (
          <section
            role="dialog"
            aria-label="Confirm all verified TVDb dates"
            className={styles.confirmPanel}
          >
            <h3>Verify all {verifiedCandidates.length} dates?</h3>
            <p>
              Apply only the currently verified TVDb air dates for{' '}
              {current.seriesTitle}. The {current.review} manual-review and{' '}
              {current.unmatched} unmatched episodes will be skipped.
            </p>
            <p className={styles.helper}>
              The server rechecks the complete verified snapshot, IMDb
              identities, episode numbering and missing dates. Either every
              verified date and its reversible audit history is saved, or none
              are. Existing dates, files and monitoring are never replaced.
            </p>
            <div className={styles.actions}>
              <button type="button" disabled={working} onClick={cancelBulk}>
                Cancel
              </button>
              <button
                type="button"
                className={styles.primaryButton}
                disabled={working || !bulkEligible}
                onClick={confirmBulk}
              >
                {bulkApply.isPending ? 'Applying…' : 'Confirm verified dates'}
              </button>
            </div>
          </section>
        ) : null}

        {pending && current ? (
          <section
            role="dialog"
            aria-label="Confirm TVDb date decision"
            className={styles.confirmPanel}
          >
            <h3>Confirm the date change</h3>
            <p>
              {pending.action === 'apply'
                ? 'Use the suggested TVDb date for this IMDb episode?'
                : 'Remove only the date set by this approval?'}
            </p>
            <p className={styles.helper}>
              Only AirDate and AirDateUtc can change. The server rechecks
              current IMDb ownership and matches before saving; all other
              episode fields and files remain untouched.
            </p>
            <div className={styles.actions}>
              <button type="button" disabled={working} onClick={cancelPending}>
                Cancel
              </button>
              <button
                type="button"
                className={styles.primaryButton}
                disabled={working}
                onClick={confirm}
              >
                {working ? 'Saving…' : 'Confirm date only'}
              </button>
            </div>
          </section>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default SeriesTvdbAirDateFallbackPage;
