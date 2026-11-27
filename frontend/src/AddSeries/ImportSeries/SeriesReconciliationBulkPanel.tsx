import React, { useCallback, useMemo, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import Alert from 'Components/Alert';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import { kinds } from 'Helpers/Props';
import styles from './SeriesIdentityReconciliationPage.css';

const API = '/series/identity-reconciliation';
const ROOT = '/api/v3';
const PAGE_SIZE = 50;

type RunStatus = 'idle' | 'running' | 'paused' | 'completed' | 'failed';
type Action = 'apply';

interface BulkProgress {
  runId: number;
  phase: 'scan' | 'apply';
  status: RunStatus;
  stopRequested: boolean;
  error: string;
  totalSeries: number;
  scannedSeries: number;
  pendingSeries: number;
  verifiedSeries: number;
  attentionSeries: number;
  readyToApplyEpisodes: number;
  reviewSeries: number;
  unmatchedSeries: number;
  excludedSeries: number;
  completedSeries: number;
  failedSeries: number;
  blockedSeries: number;
  staleSeries: number;
  verifiedEpisodes: number;
  reviewEpisodes: number;
  unmatchedEpisodes: number;
  excludedEpisodes: number;
  appliedEpisodes: number;
}
interface BulkItem {
  seriesId: number;
  runId: number;
  title: string;
  status: string;
  verified: number;
  review: number;
  unmatched: number;
  excluded: number;
  applied: number;
  legacyEpisodes: number;
  reason: string;
}
interface BulkRequest {
  confirm: boolean;
  runId?: number;
  forceAll?: boolean;
}
interface Props {
  onExpandSeries: (seriesId: number) => void;
  renderDetails: (seriesId: number, onParentUpdated: () => void) => React.ReactNode;
}

const filters = [
  { key: 'exceptions', value: 'Needs attention' },
  { key: 'verified', value: 'Number matched' },
  { key: 'review', value: 'Needs review' },
  { key: 'unmatched', value: 'Unmatched' },
  { key: 'blocked', value: 'Blocked' },
  { key: 'failed', value: 'Failed' },
  { key: 'stale', value: 'Changed since scan' },
  { key: 'excluded', value: 'Excluded' },
  { key: 'completed', value: 'Completed' },
  { key: 'queued', value: 'Pending' },
  { key: 'all', value: 'All Series' },
];

function SeriesReconciliationBulkPanel({
  onExpandSeries, renderDetails,
}: Props) {
  const queryClient = useQueryClient();
  const [filter, setFilter] = useState('exceptions');
  const [page, setPage] = useState(1);
  const [showScan, setShowScan] = useState(false);
  const [showQueue, setShowQueue] = useState(true);
  const [expandedId, setExpandedId] = useState(0);
  // Mark only manually corrected rows from the CURRENT bulk run. The
  // historical bulk snapshot must not be shown as a fresh re-scan result.
  const [correctedRows, setCorrectedRows] = useState<Record<string, boolean>>({});
  const [pending, setPending] = useState<Action | null>(null);

  const progressQuery = useApiQuery<BulkProgress>({
    path: API + '/bulk/progress',
    apiRoot: ROOT,
    queryOptions: { refetchInterval: 2500, staleTime: 0 },
  });
  const progress = progressQuery.data;
  const runId = progress?.runId ?? 0;
  const resultsQuery = useApiQuery<BulkItem[]>({
    path: API + '/bulk/results',
    apiRoot: ROOT,
    queryParams: { runId, filter, page, pageSize: PAGE_SIZE },
    queryOptions: {
      enabled: runId > 0 && showQueue,
      staleTime: 0,
      refetchInterval: 5000,
    },
  });
  const invalidation = () => {
    queryClient.invalidateQueries({ queryKey: [ROOT, API + '/bulk/progress'] });
    queryClient.invalidateQueries({ queryKey: [ROOT, API + '/bulk/results'] });
  };
  const mutationOptions = {
    onSuccess: () => {
      setPending(null);
      setPage(1);
      invalidation();
    },
  };
  const scan = useApiMutation<BulkProgress, BulkRequest>({
    path: API + '/bulk/scan', apiRoot: ROOT, method: 'POST', mutationOptions,
  });
  const stop = useApiMutation<BulkProgress, BulkRequest>({
    path: API + '/bulk/stop', apiRoot: ROOT, method: 'POST', mutationOptions,
  });
  const resume = useApiMutation<BulkProgress, BulkRequest>({
    path: API + '/bulk/resume', apiRoot: ROOT, method: 'POST', mutationOptions,
  });
  const retry = useApiMutation<BulkProgress, BulkRequest>({
    path: API + '/bulk/retry', apiRoot: ROOT, method: 'POST', mutationOptions,
  });
  const apply = useApiMutation<BulkProgress, BulkRequest>({
    path: API + '/bulk/apply-verified',
    apiRoot: ROOT, method: 'POST', mutationOptions,
  });

  const isWorking = [scan, stop, resume, retry, apply].some((job) => job.isPending);
  const isRunning = progress?.status === 'running';
  const canApply = progress?.status === 'completed' && progress.phase === 'scan' &&
    progress.pendingSeries === 0 && progress.readyToApplyEpisodes > 0;
  const error = progressQuery.error || resultsQuery.error || scan.error ||
    stop.error || resume.error || retry.error || apply.error;
  const exceptions = progress?.attentionSeries ?? 0;

  const totalShown = useMemo(() => {
    if (!progress) {
      return 0;
    }

    switch (filter) {
      case 'exceptions': return exceptions;
      case 'verified': return progress.verifiedSeries;
      case 'review': return progress.reviewSeries;
      case 'unmatched': return progress.unmatchedSeries;
      case 'blocked': return progress.blockedSeries;
      case 'failed': return progress.failedSeries;
      case 'stale': return progress.staleSeries;
      case 'excluded': return progress.excludedSeries;
      case 'completed': return progress.completedSeries;
      case 'queued': return progress.pendingSeries;
      case 'all': return progress.totalSeries;
      default: return 0;
    }
  }, [filter, progress, exceptions]);

  const toggleSeries = useCallback((seriesId: number) => {
    const next = expandedId === seriesId ? 0 : seriesId;
    setExpandedId(next);
    onExpandSeries(next);
  }, [expandedId, onExpandSeries]);

  const handleRowClick = useCallback(
    (event: React.MouseEvent<HTMLTableRowElement>) => {
      toggleSeries(Number(event.currentTarget.dataset.seriesId));
    },
    [toggleSeries]
  );

  const handleRowKeyDown = useCallback(
    (event: React.KeyboardEvent<HTMLTableRowElement>) => {
      // Ignore keys originating from future interactive row descendants.
      if (
        event.target === event.currentTarget &&
        (event.key === 'Enter' || event.key === ' ')
      ) {
        event.preventDefault();
        toggleSeries(Number(event.currentTarget.dataset.seriesId));
      }
    },
    [toggleSeries]
  );

  const confirm = () => apply.mutate({ confirm: true, runId });
  const title = 'Apply SxxEyy-matched IMDb episode IDs across the library?';
  const message =
    'This mode trusts the library SxxEyy organization and ignores episode titles and runtimes. Each Series is rechecked against its original snapshot. Missing, duplicate or conflicting slots cannot be applied. Media and file associations remain unchanged.';

  return (
    <>
      <section className={styles.panel + ' ' + styles.reconciliationSection}>
        <div className={styles.disclosureTop}>
          <button type="button" className={styles.disclosureToggle}
            aria-expanded={showScan}
            aria-controls="reconciliation-library-scan"
            onClick={() => setShowScan((open) => !open)}>
            <span aria-hidden="true" className={styles.neonQueueArrow +
              (showScan ? ' ' + styles.neonQueueArrowOpen : '')} />
            <strong>Library-wide ID reconciliation</strong>
            <span className={styles.disclosureHint}>
              {runId === 0 ? 'Not scanned' :
                (progress?.phase === 'apply' ? 'Apply' : 'Scan') +
                ': ' + progress?.status}
            </span>
          </button>
          {runId !== 0 ? (
            <div className={styles.disclosureMetrics} role="status">
              <span>{(progress?.scannedSeries ?? 0).toLocaleString()} /
                {' '}{(progress?.totalSeries ?? 0).toLocaleString()} Series</span>
              <span>{exceptions.toLocaleString()} attention</span>
              <span>{(progress?.pendingSeries ?? 0).toLocaleString()} pending</span>
            </div>
          ) : null}
        </div>
        {error ? (
          <Alert kind={kinds.DANGER}>
            {error.message || 'Bulk reconciliation failed.'}
            {' '}No unconfirmed episode changes were applied.
          </Alert>
        ) : null}
        {progress?.error ? (
          <Alert kind={kinds.WARNING}>{progress.error}</Alert>
        ) : null}
        {showScan ? (
          <div id="reconciliation-library-scan" className={styles.disclosureBody}>
            <p className={styles.hint}>
              Read-only inventory of local SxxEyy and IMDb slots.
              Episode IDs change only after a separate confirmation.
            </p>
            <div className={styles.controls}>
              <button className={styles.primaryButton}
                disabled={isRunning || isWorking}
                onClick={() => scan.mutate({ confirm: true, forceAll: false })}>
                {runId ? 'New Scan (skip completed)' : 'Scan All Series'}
              </button>
              {runId !== 0 ? (
                <>
                  <button disabled={isRunning || isWorking}
                    onClick={() => scan.mutate({ confirm: true, forceAll: true })}>Rescan All</button>
                  {isRunning ? (
                    <button disabled={isWorking || progress?.stopRequested}
                      onClick={() => stop.mutate({ confirm: true, runId })}>
                      {progress?.stopRequested ? 'Stopping…' : 'Stop'}
                    </button>
                  ) : null}
                  {progress?.status === 'paused' ? (
                    <button disabled={isWorking}
                      onClick={() => resume.mutate({ confirm: true, runId })}>Resume</button>
                  ) : null}
                  {!isRunning && exceptions > 0 ? (
                    <button disabled={isWorking}
                      onClick={() => retry.mutate({ confirm: true, runId })}>Retry unresolved</button>
                  ) : null}
                  <button className={styles.applyButton}
                    disabled={!canApply || isWorking}
                    onClick={() => setPending('apply')}>
                    Apply All {progress?.readyToApplyEpisodes ?? 0} Verified IDs
                  </button>
                </>
              ) : null}
            </div>
            {runId !== 0 ? (
              <>
                <div className={styles.bulkProgress}
                  role="progressbar"
                  aria-label="Series reconciliation scan progress"
                  aria-valuemin={0}
                  aria-valuemax={progress?.totalSeries ?? 0}
                  aria-valuenow={progress?.scannedSeries ?? 0}>
                  <div className={styles.bulkProgressFill} style={{
                    width: Math.min(100, Math.round(
                      100 * (progress?.scannedSeries ?? 0) /
                      Math.max(1, progress?.totalSeries ?? 1))) + '%',
                  }} />
                </div>
                <div className={styles.summaryRibbon}>
                  <span><strong>{progress?.verifiedSeries ?? 0}</strong> verified Series</span>
                  <span><strong>{exceptions}</strong> attention</span>
                  <span><strong>{progress?.completedSeries ?? 0}</strong> completed</span>
                  <span><strong>{progress?.excludedSeries ?? 0}</strong> excluded</span>
                  <span><strong>{progress?.failedSeries ?? 0}</strong> failed</span>
                </div>
                <div className={styles.episodeRibbon}>
                  Episodes: {(progress?.verifiedEpisodes ?? 0).toLocaleString()} verified
                  {' · '}{(progress?.reviewEpisodes ?? 0).toLocaleString()} review
                  {' · '}{(progress?.unmatchedEpisodes ?? 0).toLocaleString()} unmatched
                  {' · '}{(progress?.appliedEpisodes ?? 0).toLocaleString()} applied
                </div>
              </>
            ) : null}
          </div>
        ) : null}
      </section>

      {runId !== 0 ? (
        <section className={styles.panel + ' ' + styles.reconciliationSection}>
          <div className={styles.disclosureTop}>
            <button type="button" className={styles.disclosureToggle}
              aria-expanded={showQueue}
              aria-controls="reconciliation-queue-results"
              onClick={() => setShowQueue((open) => !open)}>
              <span aria-hidden="true" className={styles.neonQueueArrow +
                (showQueue ? ' ' + styles.neonQueueArrowOpen : '')} />
              <strong>Reconciliation queue</strong>
              <span className={styles.disclosureHint}>
                {showQueue ? 'Hide Results' : 'Show Results'}
                {' '}({totalShown.toLocaleString()} in filter)
              </span>
            </button>
            <div className={styles.disclosureTools}>
              <label className={styles.queueFilterLabel}>
              <span>Show:</span>
              <select aria-label="Filter reconciliation results" value={filter}
                onChange={(event) => {
                  setFilter(event.target.value);
                  setPage(1);
                  setExpandedId(0);
                  onExpandSeries(0);
                }}>
                {filters.map((item) => (
                  <option key={item.key} value={item.key}>{item.value}</option>
                ))}
              </select>
              </label>
            </div>
          </div>
          {showQueue ? (
            <div id="reconciliation-queue-results" className={styles.queueBody}>
          <div className={styles.tableScroll}>
            <table className={styles.table + ' ' + styles.queueTable}>
              <thead>
                <tr>
                  <th>Series title</th>
                  <th>Result / reason</th>
                  <th>Episode IDs</th>
                </tr>
              </thead>
              <tbody>
                {(resultsQuery.data ?? []).map((item) => {
                  const updated = correctedRows[runId + ':' + item.seriesId];
                  const status = updated ? 'IMDb title corrected' : item.status;
                  const reason = updated
                    ? 'Parent IMDb identity saved. Fresh episode preview is below; bulk status updates after retry or rescan.'
                    : item.reason;
                  return (
                  <React.Fragment key={item.seriesId}>
                    <tr
                      className={styles.queueToggleRow}
                      role="button"
                      tabIndex={0}
                      data-series-id={item.seriesId}
                      aria-label={`Toggle reconciliation details for ${item.title}`}
                      aria-expanded={expandedId === item.seriesId}
                      aria-controls={`reconciliation-series-${item.seriesId}`}
                      onClick={handleRowClick}
                      onKeyDown={handleRowKeyDown}
                    >
                      <td>
                        <span className={styles.queueTitle}>
                          <span
                            aria-hidden="true"
                            className={styles.neonQueueArrow +
                              (expandedId === item.seriesId
                                ? ' ' + styles.neonQueueArrowOpen : '')}
                          />
                          <strong>{item.title}</strong>
                        <span className={styles.queueSubtle}>ID {item.seriesId}</span>
                        </span>
                        <small className={styles.mobileQueueCounts}>
                          {item.verified} verified · {item.unmatched} unmatched
                        </small>
                      </td>
                      <td>
                        <strong>{status}</strong>
                        <small className={styles.queueReason} title={reason}>
                          {reason}
                        </small>
                      </td>
                      <td>
                        <small className={styles.queueCountsInline}>
                          {item.verified} verified · {item.applied} applied
                          {' · '}{item.review} review · {item.unmatched} unmatched
                        </small>
                      </td>
                    </tr>
                    {expandedId === item.seriesId ? (
                      <tr className={styles.queueExpandedRow}>
                        <td colSpan={3} id={'reconciliation-series-' + item.seriesId}>
                          <p className={styles.queueFullReason}>
                            <strong>{status}:</strong> {reason}
                          </p>
                          {renderDetails(item.seriesId, () => setCorrectedRows((rows) => ({
                            ...rows, [runId + ':' + item.seriesId]: true,
                          })))}
                        </td>
                      </tr>
                    ) : null}
                  </React.Fragment>
                  );
                })}
              </tbody>
            </table>
          </div>
          <div className={styles.controls}>
            <button disabled={page <= 1} onClick={() => {
              setExpandedId(0);
              onExpandSeries(0);
              setPage((n) => n - 1);
            }}>
              Previous
            </button>
            <span>Page {page} of {Math.max(1, Math.ceil(totalShown / PAGE_SIZE))}</span>
            <button disabled={page * PAGE_SIZE >= totalShown}
              onClick={() => {
                setExpandedId(0);
                onExpandSeries(0);
                setPage((n) => n + 1);
              }}>
              Next
            </button>
          </div>
            </div>
          ) : null}
        </section>
      ) : null}
      <ConfirmModal
        isOpen={pending !== null}
        title={title}
        message={message}
        kind={pending === 'apply' ? 'warning' : 'primary'}
        confirmLabel={pending === 'apply' ? 'Confirm Apply Verified' : 'Confirm'}
        onConfirm={confirm}
        onCancel={() => setPending(null)}
      />
    </>
  );
}

export default SeriesReconciliationBulkPanel;
