import React, { useCallback, useMemo, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import Alert from 'Components/Alert';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import { kinds } from 'Helpers/Props';
import SeriesFixMatchPanel from 'Series/Details/SeriesFixMatchPanel';
import SeriesReconciliationBulkPanel from './SeriesReconciliationBulkPanel';
import styles from './SeriesIdentityReconciliationPage.css';

type MatchStatus = 'verified' | 'review' | 'unmatched' | 'excluded' | 'applied';

interface IdentitySummary {
  seriesId: number;
  title: string;
  tvdbId: number;
  imdbId?: string;
  legacyEpisodes: number;
  episodesWithFiles: number;
  appliedMappings: number;
  excluded: boolean;
  status: string;
}
interface Candidate {
  imdbId: string;
  title?: string;
  seasonNumber: number;
  episodeNumber: number;
  runtimeMinutes: number;
}
interface IdentityRow {
  episodeId: number;
  tvdbEpisodeId: number;
  seasonNumber: number;
  episodeNumber: number;
  title: string;
  existingForeignId?: string;
  suggestedImdbId?: string;
  fileName?: string;
  status: MatchStatus;
  reason: string;
  evidence?: string;
  monitored: boolean;
  episodeFileId: number;
  candidates: Candidate[];
}
interface IdentityPreview {
  seriesId: number;
  seriesTitle: string;
  imdbId: string;
  tvdbId: number;
  seriesExcluded: boolean;
  verificationToken?: string;
  yearEvidence?: string;
  blockers: string[];
  episodes: IdentityRow[];
  verified: number;
  review: number;
  unmatched: number;
  excluded: number;
  applied: number;
  canApply: boolean;
}
interface IdentityHistory {
  id: number;
  episodeId: number;
  seriesId: number;
  action: string;
  imdbEpisodeId?: string;
  evidence?: string;
  recordedAtUtc: string;
}
interface MutationRequest {
  seriesId: number;
  episodeId?: number;
  imdbEpisodeId?: string;
  verificationToken?: string;
  confirm: boolean;
  excluded?: boolean;
}
type ActionKind = 'apply-verified' | 'apply-manual' | 'exclude-series' |
  'exclude-episode' | 'retry-episode' | 'undo';
interface ActionChoice {
  kind: ActionKind;
  episodeId?: number;
  imdbEpisodeId?: string;
  count?: number;
}

const API = '/series/identity-reconciliation';
// These endpoints are V3ApiController routes; do not use the default v5 root.
const SERIES_RECONCILIATION_API_ROOT = '/api/v3';
const PAGE_SIZE = 75;
const statusLabels: Record<MatchStatus, string> = {
  verified: 'Number matched', review: 'Needs review',
  unmatched: 'Unmatched', excluded: 'Excluded', applied: 'Applied',
};

function SeriesIdentityReconciliationPage() {
  const queryClient = useQueryClient();
  const [seriesId, setSeriesId] = useState(0);
  const [scannedId, setScannedId] = useState(0);
  const [statusFilter, setStatusFilter] = useState('all');
  const [rowLimit, setRowLimit] = useState(PAGE_SIZE);
  const [historyLimit, setHistoryLimit] = useState(35);
  const [candidateIds, setCandidateIds] = useState<Record<number, string>>({});
  const [pending, setPending] = useState<ActionChoice | null>(null);
  const [info, setInfo] = useState('');

  const list = useApiQuery<IdentitySummary[]>({
    path: API,
    apiRoot: SERIES_RECONCILIATION_API_ROOT,
  });
  const preview = useApiQuery<IdentityPreview>({
    path: API + '/preview',
    apiRoot: SERIES_RECONCILIATION_API_ROOT,
    queryParams: { seriesId: scannedId },
    queryOptions: { enabled: scannedId > 0, staleTime: 0 },
  });
  const history = useApiQuery<IdentityHistory[]>({
    path: API + '/history',
    apiRoot: SERIES_RECONCILIATION_API_ROOT,
    queryParams: { seriesId: scannedId },
    queryOptions: { enabled: scannedId > 0, staleTime: 0 },
  });

  const refresh = useCallback(() => {
    queryClient.invalidateQueries({ queryKey: [SERIES_RECONCILIATION_API_ROOT, API] });
    queryClient.invalidateQueries({ queryKey: [SERIES_RECONCILIATION_API_ROOT, API + '/preview'] });
    queryClient.invalidateQueries({ queryKey: [SERIES_RECONCILIATION_API_ROOT, API + '/history'] });
    queryClient.invalidateQueries({ queryKey: ['/episode'] });
  }, [queryClient]);

  const mutationOptions = {
    onSuccess: () => {
      setInfo('Decision saved. Preview and audit history refreshed.');
      setPending(null);
      refresh();
    },
  };
  const applyVerified = useApiMutation<unknown, MutationRequest>({
    path: API + '/apply-verified',
    apiRoot: SERIES_RECONCILIATION_API_ROOT,
    method: 'POST',
    mutationOptions,
  });
  const applyManual = useApiMutation<unknown, MutationRequest>({
    path: API + '/apply-manual',
    apiRoot: SERIES_RECONCILIATION_API_ROOT,
    method: 'POST',
    mutationOptions,
  });
  const excludeSeries = useApiMutation<unknown, MutationRequest>({
    path: API + '/exclude-series',
    apiRoot: SERIES_RECONCILIATION_API_ROOT,
    method: 'POST',
    mutationOptions,
  });
  const excludeEpisode = useApiMutation<unknown, MutationRequest>({
    path: API + '/exclude-episode',
    apiRoot: SERIES_RECONCILIATION_API_ROOT,
    method: 'POST',
    mutationOptions,
  });
  const undo = useApiMutation<unknown, MutationRequest>({
    path: API + '/undo',
    apiRoot: SERIES_RECONCILIATION_API_ROOT,
    method: 'POST',
    mutationOptions,
  });
  const working = [
    applyVerified, applyManual, excludeSeries, excludeEpisode, undo,
  ].some((item) => item.isPending);
  const all = list.data ?? [];
  const selected = all.find((item) => item.seriesId === seriesId);
  const current = scannedId === seriesId ? preview.data : undefined;
  const scan = useCallback(() => {
    if (seriesId <= 0) {
      return;
    }

    setPending(null);
    setInfo('');
    setCandidateIds({});
    setRowLimit(PAGE_SIZE);
    setHistoryLimit(35);
    setStatusFilter('all');
    if (scannedId === seriesId) {
      preview.refetch();
      history.refetch();
    } else {
      setScannedId(seriesId);
    }
  }, [seriesId, scannedId, preview, history]);

  const filteredRows = useMemo(() =>
    (current?.episodes ?? []).filter((row) =>
      statusFilter === 'all' || row.status === statusFilter),
  [current, statusFilter]);

  const requestAction = useCallback((action: ActionChoice) => {
    setPending(action);
    setInfo('');
  }, []);
  const act = useCallback(() => {
    if (!pending || !current || !seriesId || working) {
      return;
    }

    const request: MutationRequest = {
      seriesId,
      confirm: true,
      episodeId: pending.episodeId,
      imdbEpisodeId: pending.imdbEpisodeId,
      verificationToken: current.verificationToken,
      excluded: pending.kind === 'exclude-series' ||
        pending.kind === 'exclude-episode',
    };

    switch (pending.kind) {
      case 'apply-verified':
        applyVerified.mutate(request);
        break;
      case 'apply-manual':
        applyManual.mutate(request);
        break;
      case 'exclude-series':
        excludeSeries.mutate({ ...request, excluded: !current.seriesExcluded });
        break;
      case 'exclude-episode':
      case 'retry-episode':
        excludeEpisode.mutate(request);
        break;
      case 'undo':
        undo.mutate(request);
        break;
    }
  }, [
    pending, current, seriesId, working,
    applyVerified, applyManual, excludeSeries, excludeEpisode, undo,
  ]);

  const error = list.error || preview.error || history.error ||
    applyVerified.error || applyManual.error ||
    excludeSeries.error || excludeEpisode.error || undo.error;

  return (
    <PageContent title="Series ID Reconciliation">
      <PageContentBody>
        <section className={styles.compactIntro}>
          <strong>TVDB → IMDb episode reconciliation</strong>
          <span>
            Match by verified Series identity and SxxEyy slots, not episode
            titles. Scans are read-only; original TVDB IDs, files and
            monitoring are retained.
          </span>
        </section>
        {error ? (
          <Alert kind={kinds.DANGER}>
            {error?.message ||
              'Reconciliation request failed. No episode changes were confirmed.'}
            {' '}Check System → Events for further diagnostics.
          </Alert>
        ) : null}
        {info ? <Alert kind={kinds.INFO}>{info}</Alert> : null}
        <SeriesReconciliationBulkPanel
          onExpandSeries={(id) => {
            setSeriesId(id);
            setScannedId(0);
            setPending(null);
            setInfo('');
            setCandidateIds({});
            setRowLimit(PAGE_SIZE);
            setHistoryLimit(35);
            setStatusFilter('all');
          }}
          renderDetails={(id, onParentUpdated) => (
            <div className={styles.inlineInspector}>
              <div className={styles.inlineActions}>
                <button type="button" className={styles.primaryButton}
                  disabled={!id || list.isFetching}
                  onClick={scan}>
                  {preview.isFetching && scannedId === id
                    ? 'Scanning…' : 'Preview numbered episode matches'}
                </button>
                {selected ? (
                  <span className={styles.hint}>
                    TVDB {selected.tvdbId} · IMDb {selected.imdbId || 'not set'}
                    {' '}· {selected.episodesWithFiles} linked files
                  </span>
                ) : null}
              </div>
              {selected ? (
                <SeriesFixMatchPanel
                  key={id}
                  seriesId={id}
                  title={selected.title}
                  tvdbId={selected.tvdbId}
                  imdbId={selected.imdbId}
                  onSaved={(result) => {
                    setInfo(result.message);
                    refresh();
                    // Refresh only THIS Series in a read-only preview
                    // after saving the explicitly chosen parent identity.
                    // The previous bulk snapshot is marked stale in its row.
                    setScannedId(id);
                    onParentUpdated();
                  }}
                />
              ) : <LoadingIndicator />}
              {current ? (
                        <>
                          <section className={styles.panel}>
                            <div className={styles.sectionHeader}>
                              <h3>{current.seriesTitle}: preview</h3>
                              <button onClick={() => {
                                setPending(null);
                                preview.refetch();
                              }}>Retry unresolved / Refresh scan</button>
                            </div>
                            <div className={styles.stats + ' ' + styles.compactStats}>
                              <div><strong>{current.verified}</strong><span>Number matched</span></div>
                              <div><strong>{current.review}</strong><span>Needs review</span></div>
                              <div><strong>{current.unmatched}</strong><span>Unmatched</span></div>
                              <div><strong>{current.excluded}</strong><span>Excluded</span></div>
                              <div><strong>{current.applied}</strong><span>Applied</span></div>
                            </div>
                            {current.yearEvidence ? (
                              <div className={styles.yearEvidence} role="status">
                                <strong>Year difference verified:</strong>
                                {' '}{current.yearEvidence}
                              </div>
                            ) : null}
                            {current.blockers.map((reason, index) => (
                              <Alert key={index} kind={kinds.WARNING}>{reason}</Alert>
                            ))}
                            <div className={styles.controls}>
                              <button className={styles.applyButton}
                                disabled={!current.canApply || working}
                                onClick={() => requestAction({
                                  kind: 'apply-verified', count: current.verified,
                                })}>
                                Apply {current.verified} Number Matches (selected Series)
                              </button>
                              <button disabled={working}
                                onClick={() => requestAction({ kind: 'exclude-series' })}>
                                {current.seriesExcluded ? 'Include Series' : 'Exclude Series'}
                              </button>
                            </div>
                            <p className={styles.hint}>
                              Number matches require unique SxxEyy slots and compatible
                              file naming; titles and runtimes are not compared.
                              Review and explicit confirmation remain required to apply.
                            </p>
                          </section>

                          <section className={styles.panel}>
                            <div className={styles.sectionHeader}>
                              <h3>Episode comparison</h3>
                              <label>
                                Filter
                                <select value={statusFilter}
                                  onChange={(event) => {
                                    setStatusFilter(event.target.value);
                                    setRowLimit(PAGE_SIZE);
                                  }}>
                                  <option value="all">All</option>
                                  {Object.entries(statusLabels).map(([value, label]) => (
                                    <option key={value} value={value}>{label}</option>
                                  ))}
                                </select>
                              </label>
                            </div>
                            <div className={styles.tableScroll}>
                              <table className={styles.table}>
                                <thead>
                                  <tr>
                                    <th>Imported TVDB episode</th>
                                    <th>Proposed IMDb identity</th>
                                    <th>Assessment and evidence</th>
                                    <th>Action</th>
                                  </tr>
                                </thead>
                                <tbody>
                                  {filteredRows.slice(0, rowLimit).map((row) => (
                                    <tr key={row.episodeId}>
                                      <td>
                                        <strong>
                                          S{String(row.seasonNumber).padStart(2, '0')}
                                          E{String(row.episodeNumber).padStart(2, '0')}
                                        </strong>
                                        <small>TVDB ID {row.tvdbEpisodeId}</small>
                                        {row.fileName ? (
                                          <small title={row.fileName}>
                                            File: {row.fileName}
                                          </small>
                                        ) : null}
                                      </td>
                                      <td>
                                        <strong>{row.suggestedImdbId || 'Unresolved'}</strong>
                                        {row.candidates.length ? (
                                          <small>{row.candidates.length} candidates shown</small>
                                        ) : null}
                                        {(row.status === 'review' || row.status === 'unmatched') &&
                                          row.candidates.length > 0 ? (
                                          <select aria-label={'IMDb candidate for S' +
                                            row.seasonNumber + 'E' + row.episodeNumber}
                                            value={candidateIds[row.episodeId] ?? ''}
                                            onChange={(event) => setCandidateIds((ids) => ({
                                              ...ids, [row.episodeId]: event.target.value,
                                            }))}>
                                            <option value="">Select IMDb episode</option>
                                            {row.candidates.map((candidate) => (
                                              <option key={candidate.imdbId}
                                                value={candidate.imdbId}>
                                                {candidate.imdbId} · S{candidate.seasonNumber}
                                                E{candidate.episodeNumber}
                                              </option>
                                            ))}
                                          </select>
                                        ) : null}
                                      </td>
                                      <td>
                                        <strong>{statusLabels[row.status] ?? row.status}</strong>
                                        <small>{row.reason}</small>
                                        {row.evidence ? (
                                          <small className={styles.evidence} title={row.evidence}>
                                            {row.evidence}
                                          </small>
                                        ) : null}
                                      </td>
                                      <td>
                                        <div className={styles.rowActions}>
                                          {row.status === 'applied' ? (
                                            <button disabled={working}
                                              onClick={() => requestAction({
                                                kind: 'undo', episodeId: row.episodeId,
                                              })}>Undo</button>
                                          ) : row.status === 'excluded' ? (
                                            <button disabled={working}
                                              onClick={() => requestAction({
                                                kind: 'retry-episode', episodeId: row.episodeId,
                                              })}>Include / Retry</button>
                                          ) : (
                                            <>
                                              {row.status !== 'verified' ? (
                                                <button disabled={!candidateIds[row.episodeId] || working ||
                                                  current.blockers.length > 0}
                                                  onClick={() => requestAction({
                                                    kind: 'apply-manual',
                                                    episodeId: row.episodeId,
                                                    imdbEpisodeId: candidateIds[row.episodeId],
                                                  })}>
                                                  Review & Approve
                                                </button>
                                              ) : null}
                                              <button disabled={working}
                                                onClick={() => requestAction({
                                                  kind: 'exclude-episode', episodeId: row.episodeId,
                                                })}>Exclude</button>
                                            </>
                                          )}
                                        </div>
                                      </td>
                                    </tr>
                                  ))}
                                </tbody>
                              </table>
                            </div>
                            {filteredRows.length > rowLimit ? (
                              <button onClick={() => setRowLimit((limit) => limit + PAGE_SIZE)}>
                                Show more ({filteredRows.length - rowLimit} remaining)
                              </button>
                            ) : null}
                            <p className={styles.hint}>
                              {Math.min(filteredRows.length, rowLimit)} of {filteredRows.length}
                              {' '}episodes displayed.
                            </p>
                          </section>

                          <details className={styles.panel + ' ' + styles.historyDisclosure}>
                            <summary>
                              Mapping history & undo ({(history.data ?? []).length} recorded)
                            </summary>
                            <p className={styles.hint}>
                              Audit decisions remain available; Undo is guarded by the
                              original episode ID and linked-file snapshot.
                            </p>
                            {history.isFetching ? <LoadingIndicator /> : null}
                            <div className={styles.history}>
                              {(history.data ?? []).slice(0, historyLimit).map((event) => (
                                <div key={event.id}>
                                  <strong>{event.action}</strong> · Episode {event.episodeId}
                                  {' '}· {event.imdbEpisodeId || '—'}
                                  <small>{event.recordedAtUtc} · {event.evidence}</small>
                                </div>
                              ))}
                              {history.isFetched && !(history.data ?? []).length ? (
                                <p>No decisions for this Series yet.</p>
                              ) : null}
                            </div>
                            {(history.data ?? []).length > historyLimit ? (
                              <button onClick={() => setHistoryLimit((limit) => limit + 35)}>
                                Show more history
                              </button>
                            ) : null}
                          </details>
                        </>
                      ) : null}
            </div>
          )}
        />
        {pending && current ? (
          <section className={styles.confirmPanel} role="dialog"
            aria-label="Confirm episode reconciliation change">
            <h3>Confirm Series reconciliation decision</h3>
            <p>
              {pending.kind === 'apply-verified'
                ? 'Save ' + pending.count + ' numbering-based IMDb crosswalks? Titles and runtime were not compared.'
                : pending.kind === 'apply-manual'
                  ? 'Approve ' + pending.imdbEpisodeId + ' for episode ' +
                    pending.episodeId + ' after reviewing the evidence?'
                  : pending.kind === 'undo'
                    ? 'Restore previous identity for episode ' + pending.episodeId + '?'
                    : pending.kind === 'exclude-series'
                      ? current.seriesExcluded ? 'Resume reconciliation for this Series?'
                        : 'Exclude this Series from reconciliation?'
                      : pending.kind === 'retry-episode'
                        ? 'Retry excluded episode ' + pending.episodeId + '?'
                        : 'Exclude episode ' + pending.episodeId + '?'}
            </p>
            <p className={styles.hint}>
              Files, original TVDB IDs, monitoring, paths and dates are
              preserved. Applied choices are logged for safe undo.
            </p>
            <div className={styles.controls}>
              <button disabled={working} onClick={() => setPending(null)}>
                Cancel
              </button>
              <button className={styles.primaryButton} disabled={working}
                onClick={act}>
                {working ? 'Saving…' : 'Confirm decision'}
              </button>
            </div>
          </section>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default SeriesIdentityReconciliationPage;
