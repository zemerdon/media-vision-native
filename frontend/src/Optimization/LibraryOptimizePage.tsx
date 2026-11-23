import 'Components/NeonAction.css';
import { useQueryClient } from '@tanstack/react-query';
import React, { useCallback, useMemo, useState } from 'react';
import Command from 'Commands/Command';
import CommandNames from 'Commands/CommandNames';
import { useExecuteCommand } from 'Commands/useCommands';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { kinds } from 'Helpers/Props';
import { MovieHistoryItem } from 'Movie/Activity/MovieActivity';
import { useMovieQueue } from 'Movie/Activity/useMovieActivity';
import Movie from 'Movie/Movie';
import Series from 'Series/Series';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import History from 'typings/History';
import fetchJson from 'Utilities/Fetch/fetchJson';
import getQueryPath from 'Utilities/Fetch/getQueryPath';
import formatBytes from 'Utilities/Number/formatBytes';
import {
  getMinimumSavingsPercent,
  OptimizationManager,
  saveMinimumSavingsPercent,
} from './optimizationPercent';
import {
  matchesDryRunScope,
  OptimizeCommandScope,
} from './optimizationDryRunScope';
import OptimizationPercentField from './OptimizationPercentField';
import styles from './LibraryOptimizePage.css';

interface LibraryEntry {
  id: number;
  title: string;
  monitored: boolean;
  hasImportedFiles: boolean;
  sizeOnDisk: number;
}

interface OptimizeHistoryEvent {
  date: string;
  downloadId?: string;
  sourceTitle: string;
  eventType: string;
  data?: Record<string, string>;
}

interface OptimizeQueueItem {
  downloadId?: string;
  title?: string;
  state?: string;
  status?: string;
  trackedDownloadStatus?: string;
  statusMessages?: Array<{ title?: string; messages?: string[] }>;
}

interface SeriesQueueResponse {
  records: OptimizeQueueItem[];
}

interface SeriesHistoryResponse {
  records: History[];
}

interface OptimizationProgressSnapshot {
  running: boolean;
  previewOnly: boolean;
  stopRequested: boolean;
  stoppedEarly: boolean;
  estimatedPotentialSavingsBytes: number;
  estimatedFiles: number;
  unknownEstimateFiles: number;
  checked: number;
  total: number;
  queued: number;
  indexerFailures: number;
  reusedIndexerResponses: number;
  currentTitle: string;
  startedUtc: string;
  endedUtc?: string;
}

interface OptimizationReleaseCandidate {
  title: string;
  indexer?: string;
  quality?: string;
  protocol?: string;
  advertisedSizeBytes?: number | null;
  customFormatScore: number;
}

type OptimizationResultCategory = 'failed' | 'eligible' | 'notEligible';

interface OptimizationRejectionSummary {
  code: string;
  example: string;
  count: number;
}

interface OptimizationRejectedRelease {
  title?: string;
  indexer?: string;
  code: string;
  reason: string;
}

interface OptimizationSearchResult {
  title: string;
  category: OptimizationResultCategory;
  explanation: string;
  failedIndexerRequests: number;
  failedIndexers: string[];
  rejectionReasons: OptimizationRejectionSummary[];
  rejectedSamples: OptimizationRejectedRelease[];
  eligibleReleases: number;
  sampleRelease?: string;
  status: string;
  currentFileBytes?: number | null;
  currentFile?: string;
  notEligibleReleases: number;
  candidates: OptimizationReleaseCandidate[];
  candidatesTruncated: boolean;
}

interface OptimizationResultsPage {
  total: number;
  allResults: number;
  categoryCounts: Record<OptimizationResultCategory, number>;
  page: number;
  pageSize: number;
  previewOnly: boolean;
  startedUtc?: string;
  totalProcessed: number;
  resultsTruncated: boolean;
  records: OptimizationSearchResult[];
}

interface PageContentProps {
  manager: OptimizationManager;
  entries: LibraryEntry[];
  history: OptimizeHistoryEvent[];
  queue: readonly OptimizeQueueItem[];
  loading: boolean;
  usageUpdatedAt?: number;
}

function formatTimestamp(date?: string) {
  if (!date) return 'Not started';
  const time = new Date(date);
  return Number.isNaN(time.getTime()) ? date : time.toLocaleString();
}

function readOptimizeSectionOpen(
  manager: OptimizationManager,
  section: string,
  defaultOpen = true
) {
  try {
    const key = 'mediaVision.optimize.' + manager + '.' + section + '.open';
    const saved = window.localStorage.getItem(key);
    return saved == null ? defaultOpen : saved !== 'false';
  } catch {
    return defaultOpen;
  }
}

function persistOptimizeSectionOpen(
  manager: OptimizationManager,
  section: string,
  open: boolean
) {
  try {
    window.localStorage.setItem(
      `mediaVision.optimize.${manager}.${section}.open`,
      String(open)
    );
  } catch {
    // Presentation preferences are optional.
  }
}

function getProgress(message?: string) {
  const match = message?.match(
    /OPTIMIZE_PROGRESS (?:movies|series) (\d+)\/(\d+) queued=(\d+) title=(.*)/
  );
  if (!match) return null;
  return {
    checked: Number(match[1]),
    total: Number(match[2]),
    candidates: Number(match[3]),
    title: match[4],
  };
}

function getOutcomeStatus(
  outcome: OptimizeHistoryEvent | undefined,
  queueItem: OptimizeQueueItem | undefined
) {
  if (outcome?.eventType === 'downloadFailed') return 'Download failed';

  if (
    outcome?.eventType === 'downloadImported' ||
    outcome?.eventType === 'downloadFolderImported' ||
    outcome?.eventType === 'fileImported'
  ) {
    return 'Imported';
  }

  if (queueItem?.state === 'importBlocked') return 'Import blocked';
  if (queueItem) return 'Downloading / queued';
  return 'No final result recorded';
}

function isComplete(status: string) {
  return (
    status === 'completed' ||
    status === 'failed' ||
    status === 'aborted' ||
    status === 'cancelled' ||
    status === 'orphaned'
  );
}

interface FindingSectionProps {
  category: OptimizationResultCategory;
  label: string;
  description: string;
  open: boolean;
  onToggle: (category: OptimizationResultCategory, open: boolean) => void;
  page: number;
  onPageChange: (category: OptimizationResultCategory, page: number) => void;
  results?: OptimizationResultsPage;
  activityHeight: number;
}

function OptimizationFindingSection({
  category, label, description, open, onToggle, page, onPageChange,
  results, activityHeight,
}: FindingSectionProps) {
  const total = results?.total ?? 0;
  const pageSize = results?.pageSize ?? 20;
  const pages = Math.max(1, Math.ceil(total / pageSize));

  return (
    <details
      className={styles.findingsSection}
      open={open}
      onToggle={(event) => onToggle(category, event.currentTarget.open)}
      aria-label={label + ' optimization findings'}
    >
      <summary className={styles.findingsSummary}>
        <strong>{label}</strong>
        <span className={styles.muted}>
          {results ? String(total) + ' titles' : 'Loading…'}
        </span>
      </summary>
      <p className={styles.hint}>{description}</p>
      {!results || total === 0 ? (
        <p className={styles.muted}>
          {results ? 'No results in this section yet.' : 'Loading results…'}
        </p>
      ) : (
        <>
          <div className={styles.entries} style={{ maxHeight: activityHeight }}>
            {results.records.map((item, index) => (
              <details
                key={category + '-' + page + '-' + index + '-' + item.title}
                className={styles.activityItem}
              >
                <summary>
                  <span>{item.title}</span>
                  <em>
                    {item.failedIndexerRequests > 0
                      ? item.failedIndexerRequests + ' indexer failures'
                      : item.eligibleReleases + ' eligible · ' +
                        item.notEligibleReleases + ' rejected'}
                  </em>
                </summary>
                <div className={styles.activityDetail}>
                  <p>
                    <strong>Outcome:</strong> {item.status}
                  </p>
                  <p>
                    <strong>Why:</strong>{' '}
                    {item.explanation ||
                      'A detailed decision reason was not recorded for this result.'}
                  </p>
                  {item.failedIndexerRequests > 0 ? (
                    <p className={styles.warning}>
                      {item.failedIndexerRequests} indexer request(s) failed.
                      {item.failedIndexers?.length
                        ? ' Affected indexers: ' +
                          item.failedIndexers.join(', ') + '.'
                        : ' Review application logs for the failing indexer.'}
                      {' '}Results may be incomplete.
                    </p>
                  ) : null}
                  <p>
                    <strong>Current file size:</strong>{' '}
                    {item.currentFileBytes != null
                      ? formatBytes(item.currentFileBytes)
                      : 'Not recorded'}
                  </p>
                  {item.currentFile ? (
                    <p>
                      <strong>Current file:</strong> {item.currentFile}
                    </p>
                  ) : null}
                  <p>
                    <strong>Approved release candidates:</strong>{' '}
                    {item.eligibleReleases}
                    {' · '}
                    <strong>Other evaluated releases:</strong>{' '}
                    {item.notEligibleReleases}
                  </p>
                  {item.rejectionReasons?.length ? (
                    <div className={styles.reasonGroup}>
                      <strong>Reasons candidates were rejected</strong>
                      {item.rejectionReasons.map((reason, reasonIndex) => (
                        <div
                          key={reason.code + '-' + reasonIndex}
                          className={styles.reasonRow}
                        >
                          <strong>{reason.count}×</strong>
                          <span>
                            {reason.example || reason.code}
                            <span className={styles.muted}>
                              {' '}({reason.code})
                            </span>
                          </span>
                        </div>
                      ))}
                    </div>
                  ) : null}
                  {item.rejectedSamples?.length ? (
                    <details className={styles.rejectionSamples}>
                      <summary>
                        Sample rejected releases ({item.rejectedSamples.length})
                      </summary>
                      <div className={styles.reasonGroup}>
                        {item.rejectedSamples.map((release, rejectionIndex) => (
                          <div
                            key={rejectionIndex + '-' + release.title}
                            className={styles.reasonRow}
                          >
                            <strong>{rejectionIndex + 1}.</strong>
                            <span>
                              {release.title || 'Unnamed release'}
                              <span className={styles.muted}>
                                {' '}· {release.indexer || 'Unknown indexer'}
                                {' '}· {release.reason || release.code}
                              </span>
                            </span>
                          </div>
                        ))}
                      </div>
                      <p className={styles.hint}>
                        Bounded examples; counts above cover all recorded
                        rejection reasons, not just these examples.
                      </p>
                    </details>
                  ) : null}
                  {item.candidates?.length ? (
                    <>
                      <strong>Eligible release candidates</strong>
                      <p className={styles.hint}>
                        Ranked using this manager's rules. Indexer-advertised
                        sizes and quality labels are not verified video metadata.
                      </p>
                      {item.candidates.map((candidate, candidateIndex) => (
                        <div
                          key={candidateIndex + '-' + candidate.title}
                          className={styles.historyItem}
                        >
                          <strong>
                            {candidateIndex + 1}.{' '}
                            {candidate.title || 'Unnamed release'}
                          </strong>
                          <div className={styles.muted}>
                            Indexer: {candidate.indexer || 'Not reported'}
                            {' · '}Quality: {candidate.quality || 'Not reported'}
                            {' · '}Protocol: {candidate.protocol || 'Not reported'}
                          </div>
                          <div className={styles.muted}>
                            Advertised size:{' '}
                            {candidate.advertisedSizeBytes != null &&
                            candidate.advertisedSizeBytes > 0
                              ? formatBytes(candidate.advertisedSizeBytes)
                              : 'Unknown'}
                            {' · '}Custom format score: {candidate.customFormatScore}
                          </div>
                        </div>
                      ))}
                      {item.candidatesTruncated ? (
                        <p className={styles.hint}>
                          Showing the first {item.candidates.length} of{' '}
                          {item.eligibleReleases} approved releases.
                        </p>
                      ) : null}
                    </>
                  ) : item.eligibleReleases > 0 ? (
                    <p className={styles.hint}>
                      Eligible details were not retained for this non-preview run.
                    </p>
                  ) : null}
                  <p className={styles.hint}>
                    Search decision only; imported content and verified savings
                    are checked separately.
                  </p>
                </div>
              </details>
            ))}
          </div>
          {total > pageSize ? (
            <div className={styles.controls}>
              <button
                className={styles.secondary}
                type="button"
                disabled={page <= 1}
                onClick={() => onPageChange(category, Math.max(1, page - 1))}
              >
                Previous
              </button>
              <span className={styles.muted}>
                Page {page} / {pages}
              </span>
              <button
                className={styles.secondary}
                type="button"
                disabled={page >= pages}
                onClick={() => onPageChange(category, page + 1)}
              >
                Next
              </button>
            </div>
          ) : null}
        </>
      )}
    </details>
  );
}

function LibraryOptimizeContent({
  manager,
  entries,
  history,
  queue,
  loading,
  usageUpdatedAt,
}: PageContentProps) {
  const isMovie = manager === 'movie';
  const commandName = isMovie
    ? CommandNames.OptimizeMovie
    : CommandNames.OptimizeSeries;
  const executeCommand = useExecuteCommand();
  const queryClient = useQueryClient();
  const uiSettings = useUiSettingsValues();
  const activityRows = Math.min(
    500,
    Math.max(5, uiSettings?.optimizationActivityRows ?? 20)
  );
  const activityHeight = Math.min(
    1200,
    Math.max(160, uiSettings?.optimizationActivityHeight ?? 340)
  );
  const [scope, setScope] = useState<'all' | 'selected'>('all');
  const [percent, setPercent] = useState(() =>
    getMinimumSavingsPercent(manager)
  );
  // Fail-safe default: scanning the library must be an explicit decision
  // before a user chooses to download replacements.
  const [previewOnly, setPreviewOnly] = useState(true);
  const [selected, setSelected] = useState<number[]>([]);
  const [filter, setFilter] = useState('');
  const [resultsPages, setResultsPages] = useState<
    Record<OptimizationResultCategory, number>
  >({ failed: 1, eligible: 1, notEligible: 1 });
  const [findingsOpen, setFindingsOpen] = useState<
    Record<OptimizationResultCategory, boolean>
  >(() => ({
    failed: readOptimizeSectionOpen(manager, 'findings.failed'),
    eligible: readOptimizeSectionOpen(manager, 'findings.eligible'),
    notEligible: readOptimizeSectionOpen(manager, 'findings.notEligible', false),
  }));
  const [isClearHistoryOpen, setIsClearHistoryOpen] = useState(false);
  const [clearingHistory, setClearingHistory] = useState(false);
  const [clearHistoryError, setClearHistoryError] = useState('');
  const [stopPending, setStopPending] = useState(false);
  const [stopError, setStopError] = useState('');
  const [stopMessage, setStopMessage] = useState('');
  const [optionsOpen, setOptionsOpen] = useState(() =>
    readOptimizeSectionOpen(manager, 'options')
  );
  const [activityOpen, setActivityOpen] = useState(() =>
    readOptimizeSectionOpen(manager, 'activity')
  );
  const [runHistoryOpen, setRunHistoryOpen] = useState(() =>
    readOptimizeSectionOpen(manager, 'history')
  );

  const { data: commands = [] } = useApiQuery<Command[]>({
    path: '/command',
    queryOptions: { refetchInterval: 2000 },
  });
  const { data: commandHistory = [] } = useApiQuery<Command[]>({
    apiRoot: '/api/v3',
    path: '/optimization/history',
    queryParams: { manager },
    queryOptions: { refetchInterval: 5000 },
  });
  const { data: failedResults } = useApiQuery<OptimizationResultsPage>({
    apiRoot: '/api/v3',
    path: '/optimization/results',
    queryParams: {
      manager, category: 'failed', page: resultsPages.failed,
      pageSize: activityRows,
    },
    queryOptions: { refetchInterval: 1500 },
  });
  const { data: eligibleResults } = useApiQuery<OptimizationResultsPage>({
    apiRoot: '/api/v3',
    path: '/optimization/results',
    queryParams: {
      manager, category: 'eligible', page: resultsPages.eligible,
      pageSize: activityRows,
    },
    queryOptions: { refetchInterval: 1500 },
  });
  const { data: notEligibleResults } = useApiQuery<OptimizationResultsPage>({
    apiRoot: '/api/v3',
    path: '/optimization/results',
    queryParams: {
      manager, category: 'notEligible', page: resultsPages.notEligible,
      pageSize: activityRows,
    },
    queryOptions: { refetchInterval: 1500 },
  });
  const searchResults = failedResults ?? eligibleResults ?? notEligibleResults;
  const { data: liveProgress } =
    useApiQuery<OptimizationProgressSnapshot | null>({
      apiRoot: '/api/v3',
      path: '/optimization/progress',
      queryParams: { manager },
      queryOptions: { refetchInterval: 1000 },
    });

  const active = commands.find(
    (command) =>
      command.name === commandName &&
      (command.status === 'started' || command.status === 'queued')
  );
  const lastRun = active ?? commandHistory[0];
  const legacyProgress = getProgress(active?.message);
  const progress = liveProgress?.running
    ? {
        checked: liveProgress.checked,
        total: liveProgress.total,
        candidates: liveProgress.queued,
        title: liveProgress.currentTitle ?? '',
      }
    : legacyProgress;
  const allEligible = useMemo(
    () => entries.filter((item) => item.monitored && item.hasImportedFiles),
    [entries]
  );
  const selectedEligible = selected.filter((id) =>
    allEligible.some((item) => item.id === id)
  );
  const filteredEntries = allEligible.filter((item) =>
    item.title.toLowerCase().includes(filter.toLowerCase())
  );
  const scopedEntries =
    scope === 'all'
      ? allEligible
      : allEligible.filter((item) => selectedEligible.includes(item.id));
  // These are registered file sizes, never inferred from a release indexer.
  const currentUsage = scopedEntries.reduce(
    (sum, item) =>
      sum +
      (Number.isFinite(item.sizeOnDisk) ? Math.max(0, item.sizeOnDisk) : 0),
    0
  );

  const runStart = lastRun
    ? Date.parse(lastRun.started || lastRun.queued)
    : NaN;
  const runEnd =
    lastRun && isComplete(lastRun.status)
      ? Date.parse(lastRun.ended)
      : Number.POSITIVE_INFINITY;
  const runHistory = history
    .filter((item) => {
      const when = Date.parse(item.date);
      return (
        item.data?.optimizationMinimumSavingsPercent != null &&
        Number.isFinite(runStart) &&
        when >= runStart - 1000 &&
        when <= runEnd + 1000 &&
        (item.eventType === 'downloadGrabbed' || item.eventType === 'grabbed')
      );
    })
    .sort((left, right) => Date.parse(right.date) - Date.parse(left.date));

  const grabbedById = new Map<string, OptimizeHistoryEvent>();

  for (const item of runHistory) {
    const id = item.downloadId || item.sourceTitle;
    if (!grabbedById.has(id)) grabbedById.set(id, item);
  }

  const outcomes = Array.from(grabbedById.values()).map((item) => {
    const other = history.find(
      (row) =>
        row.downloadId &&
        row.downloadId === item.downloadId &&
        row.date >= item.date &&
        (row.eventType === 'downloadImported' ||
          row.eventType === 'downloadFolderImported' ||
          row.eventType === 'fileImported' ||
          row.eventType === 'downloadFailed')
    );
    const inQueue = queue.find((row) => row.downloadId === item.downloadId);
    const state = getOutcomeStatus(other, inQueue);
    const warnings = (inQueue?.statusMessages ?? []).flatMap(
      (entry) => entry.messages ?? []
    );
    const details = other?.data?.message ?? warnings.join(' · ') ?? '';
    return { ...item, state, details, other, inQueue };
  });
  const verifiedSavings = outcomes.reduce((saved, item) => {
    const reported = item.other?.data?.optimizationSavedBytes;
    if (item.state !== 'Imported' || reported == null) return saved;
    const bytes = Number(reported);
    return Number.isFinite(bytes) ? saved + bytes : saved;
  }, 0);
  const hasVerifiedSavings = outcomes.some(
    (item) =>
      item.state === 'Imported' &&
      item.other?.data?.optimizationSavedBytes != null &&
      Number.isFinite(Number(item.other.data.optimizationSavedBytes))
  );
  const imported = outcomes.filter((item) => item.state === 'Imported').length;
  let measuredSavingsDisplay = 'No verified replacements yet';

  if (imported) {
    measuredSavingsDisplay = 'Not recorded for these imports';
  }

  if (hasVerifiedSavings) {
    measuredSavingsDisplay = formatBytes(Math.abs(verifiedSavings));
  }

  const failed = outcomes.filter(
    (item) => item.state === 'Download failed'
  ).length;
  const blocked = outcomes.filter(
    (item) => item.state === 'Import blocked'
  ).length;
  const isPreview = liveProgress?.running
    ? liveProgress.previewOnly
    : Boolean(
        (lastRun?.body as unknown as { previewOnly?: boolean } | undefined)
          ?.previewOnly
      );

  let activityStatus: string = lastRun?.status ?? 'No recent run';
  let activityStatusHeading = activityStatus;

  if (liveProgress?.running) {
    activityStatus = 'Scanning';
  } else if (liveProgress?.stoppedEarly) {
    activityStatus = 'Stopped early';
  }

  if (liveProgress?.stoppedEarly) {
    activityStatusHeading = 'Stopped early — Partial Dry Run';
  } else if (lastRun?.status === 'started') {
    activityStatusHeading = 'Scanning…';
  }

  const isInvalid = !Number.isInteger(percent) || percent < 0 || percent > 90;
  const lastDryRunIsFresh = Boolean(
    !active &&
      !liveProgress?.stoppedEarly &&
      lastRun?.status === 'completed' &&
      isPreview &&
      liveProgress?.previewOnly &&
      liveProgress?.endedUtc &&
      liveProgress?.startedUtc &&
      Date.parse(liveProgress.startedUtc) ===
        Date.parse(lastRun.started || lastRun.queued) &&
      Date.now() - Date.parse(liveProgress.endedUtc) < 15 * 60 * 1000 &&
      matchesDryRunScope(
        manager,
        lastRun?.body as unknown as OptimizeCommandScope | undefined,
        scope === 'all',
        scope === 'all' ? [] : selectedEligible,
        percent
      )
  );

  const handleStart = useCallback(
    (runDryRun: boolean) => {
      const all = scope === 'all';
      if (!all && selectedEligible.length === 0) return;
      if (!Number.isInteger(percent) || percent < 0 || percent > 90) return;
      setStopError('');
      setStopMessage('');
      setResultsPages({ failed: 1, eligible: 1, notEligible: 1 });
      const minimumSavingsPercent = saveMinimumSavingsPercent(manager, percent);
      const ids = all ? [] : selectedEligible;

      if (isMovie) {
        executeCommand({
          name: CommandNames.OptimizeMovie,
          all,
          movieIds: ids,
          minimumSavingsPercent,
          previewOnly: runDryRun,
        });
      } else {
        executeCommand({
          name: CommandNames.OptimizeSeries,
          all,
          seriesIds: ids,
          minimumSavingsPercent,
          previewOnly: runDryRun,
        });
      }
    },
    [executeCommand, isMovie, manager, percent, scope, selectedEligible]
  );

  const handleStartSelectedMode = useCallback(() => {
    handleStart(previewOnly);
  }, [handleStart, previewOnly]);
  const handleStartFromDryRun = useCallback(() => {
    if (lastDryRunIsFresh) {
      handleStart(false);
    }
  }, [handleStart, lastDryRunIsFresh]);
  const handleFindingsPageChange = useCallback(
    (category: OptimizationResultCategory, page: number) => {
      setResultsPages((current) => ({
        ...current,
        [category]: Math.max(1, page),
      }));
    },
    []
  );
  const handleFindingsToggle = useCallback(
    (category: OptimizationResultCategory, open: boolean) => {
      setFindingsOpen((current) => ({ ...current, [category]: open }));
      persistOptimizeSectionOpen(manager, 'findings.' + category, open);
    },
    [manager]
  );

  const handleStop = useCallback(async () => {
    setStopPending(true);
    setStopError('');

    try {
      const response = await fetchJson<{ stopRequested: boolean }, void>({
        method: 'POST',
        path: getQueryPath(`/optimization/stop?manager=${manager}`, '/api/v3'),
        headers: {
          'X-Api-Key': window.MediaVision.apiKey,
          'X-MediaVision-Client': 'MediaVision',
        },
      });
      setStopMessage(
        response?.stopRequested
          ? 'Stop requested. The current search will finish; already queued downloads are unaffected.'
          : 'No active search is available to stop.'
      );
    } catch {
      setStopError('Could not request stop. Check the task status and retry.');
    } finally {
      setStopPending(false);
    }
  }, [manager]);

  const handleToggleOptions = useCallback(
    (event: React.SyntheticEvent<HTMLDetailsElement>) => {
      const open = event.currentTarget.open;
      setOptionsOpen(open);
      persistOptimizeSectionOpen(manager, 'options', open);
    },
    [manager]
  );
  const handleToggleActivity = useCallback(
    (event: React.SyntheticEvent<HTMLDetailsElement>) => {
      const open = event.currentTarget.open;
      setActivityOpen(open);
      persistOptimizeSectionOpen(manager, 'activity', open);
    },
    [manager]
  );
  const handleToggleHistory = useCallback(
    (event: React.SyntheticEvent<HTMLDetailsElement>) => {
      const open = event.currentTarget.open;
      setRunHistoryOpen(open);
      persistOptimizeSectionOpen(manager, 'history', open);
    },
    [manager]
  );

  const openClearHistory = useCallback(() => setIsClearHistoryOpen(true), []);
  const closeClearHistory = useCallback(() => setIsClearHistoryOpen(false), []);
  const confirmClearHistory = useCallback(async () => {
    if (active || liveProgress?.running) return;
    setClearingHistory(true);
    setClearHistoryError('');

    try {
      await fetchJson<{ cleared: number }, void>({
        method: 'DELETE',
        path: getQueryPath(
          `/optimization/history?manager=${manager}`,
          '/api/v3'
        ),
        headers: {
          'X-Api-Key': window.MediaVision.apiKey,
          'X-MediaVision-Client': 'MediaVision',
        },
      });
      setIsClearHistoryOpen(false);
      await queryClient.invalidateQueries({
        queryKey: ['/api/v3/optimization/history'],
      });
    } catch {
      setClearHistoryError(
        "Unable to clear this manager's optimization history. Please retry."
      );
    } finally {
      setClearingHistory(false);
    }
  }, [active, liveProgress?.running, manager, queryClient]);

  const handleScopeAll = useCallback(() => setScope('all'), []);
  const handleScopeSelected = useCallback(() => setScope('selected'), []);
  const handleFilterChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      setFilter(event.target.value);
    },
    []
  );
  const handlePreviewChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      setPreviewOnly(event.target.checked);
    },
    []
  );

  const handleSelect = useCallback((id: number, checked: boolean) => {
    setSelected((items) =>
      checked
        ? [...new Set([...items, id])]
        : items.filter((item) => item !== id)
    );
  }, []);

  const handleSelectedItemChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      handleSelect(Number(event.target.value), event.target.checked);
    },
    [handleSelect]
  );

  const canStart =
    !active &&
    !loading &&
    !isInvalid &&
    (scope === 'all' ? allEligible.length > 0 : selectedEligible.length > 0);
  let percentComplete: number | null = null;

  if (progress && progress.total > 0) {
    percentComplete = Math.round((progress.checked / progress.total) * 100);
  } else if (progress && progress.total === 0) {
    percentComplete = 100;
  }

  let startLabel = 'Start Optimize';

  if (active) {
    startLabel = 'Optimize running…';
  } else if (previewOnly) {
    startLabel = 'Run Dry Run';
  }

  return (
    <PageContent title="Library Optimize">
      <PageContentBody>
        <div className={styles.root}>
          <div className={styles.heading}>
            <h1>Library Optimize</h1>
            <span className={styles.muted}>
              {isMovie ? 'Movies' : 'Series'} · Independent manager
            </span>
          </div>
          <p className={styles.intro}>
            Find better releases using this manager's existing Quality and
            Release Profiles, approved sizes, indexers and download clients.
            Existing library files are protected until a replacement is
            successfully imported.
          </p>

          <div className={styles.columns}>
            <details
              open={optionsOpen}
              className={styles.panel}
              aria-label="Optimize options"
              onToggle={handleToggleOptions}
            >
              <summary className={styles.sectionSummary}>
                <strong>Options</strong>
                <span className={styles.muted}>
                  {scope === 'all' ? 'All monitored' : 'Selected'} · {percent}%
                  ·{previewOnly ? ' Dry Run' : ' Optimize'}
                </span>
              </summary>
              <div className={styles.field}>
                <strong>Scope</strong>
                <label className={styles.option}>
                  <input
                    type="radio"
                    name={`scope-${manager}`}
                    checked={scope === 'all'}
                    onChange={handleScopeAll}
                  />
                  All monitored {isMovie ? 'movies' : 'series'} with imported
                  files ({allEligible.length})
                </label>
                <label className={styles.option}>
                  <input
                    type="radio"
                    name={`scope-${manager}`}
                    checked={scope === 'selected'}
                    onChange={handleScopeSelected}
                  />
                  Selected only ({selectedEligible.length})
                </label>
              </div>
              {scope === 'selected' ? (
                <div className={styles.field}>
                  <label htmlFor={`optimize-filter-${manager}`}>
                    Search and select {isMovie ? 'movies' : 'series'}
                  </label>
                  <input
                    id={`optimize-filter-${manager}`}
                    className={styles.search}
                    value={filter}
                    placeholder="Filter titles..."
                    onChange={handleFilterChange}
                  />
                  <div className={styles.picker}>
                    {filteredEntries.slice(0, 250).map((item) => (
                      <label key={item.id} className={styles.option}>
                        <input
                          type="checkbox"
                          checked={selected.includes(item.id)}
                          value={item.id}
                          onChange={handleSelectedItemChange}
                        />
                        {item.title}
                      </label>
                    ))}
                    {filteredEntries.length > 250 ? (
                      <p className={styles.muted}>
                        Showing the first 250 matches. Refine the title filter
                        to find more.
                      </p>
                    ) : null}
                    {filteredEntries.length === 0 ? (
                      <p className={styles.muted}>
                        No eligible library items match.
                      </p>
                    ) : null}
                  </div>
                </div>
              ) : null}
              <OptimizationPercentField value={percent} onChange={setPercent} />
              {isInvalid ? (
                <p className={styles.warning}>
                  Enter a whole percentage from 0 to 90.
                </p>
              ) : null}
              <label className={styles.option}>
                <input
                  type="checkbox"
                  checked={previewOnly}
                  onChange={handlePreviewChange}
                />
                Dry Run — scan indexers and apply the same search rules, without
                downloading or importing
              </label>
              <p className={styles.hint}>
                0% means no additional saving threshold, not that every smaller
                file qualifies. Same-quality replacements must still improve
                preferred-size fit and preserve quality and custom formats.
                Completed files are checked again before import.
              </p>
              <div className={styles.controls}>
                <button
                  type="button"
                  className={styles.primary + ' mv-neon-action'}
                  disabled={!canStart}
                  onClick={handleStartSelectedMode}
                >
                  {startLabel}
                </button>
                {lastDryRunIsFresh ? (
                  <button
                    className={styles.secondary}
                    type="button"
                    disabled={!canStart}
                    onClick={handleStartFromDryRun}
                  >
                    Optimize from Dry Run
                  </button>
                ) : null}
                {active ? (
                  <button
                    className={styles.secondary}
                    type="button"
                    disabled={stopPending}
                    onClick={handleStop}
                  >
                    {stopPending ? 'Requesting…' : 'Stop after current search'}
                  </button>
                ) : null}
              </div>
              {stopError ? <p className={styles.warning}>{stopError}</p> : null}
              {stopMessage ? (
                <p className={styles.muted}>{stopMessage}</p>
              ) : null}
            </details>

            <details
              open={activityOpen}
              className={styles.panel}
              aria-label="Optimization activity"
              onToggle={handleToggleActivity}
            >
              <summary className={styles.sectionSummary}>
                <strong>Activity</strong>
                <span className={styles.muted}>
                  {lastRun
                    ? `${String(
                        liveProgress?.checked ?? 0
                      )} scanned · ${activityStatus}`
                    : 'No recent run'}
                </span>
              </summary>
              {!lastRun ? (
                <p className={styles.muted}>
                  No Optimize sessions recorded yet. Run a Dry Run or
                  optimization to see progress here.
                </p>
              ) : (
                <>
                  <div className={styles.status}>
                    <strong>{activityStatusHeading}</strong>
                    <span>
                      {isPreview ? 'Dry Run (no downloads)' : 'Optimize'}
                    </span>
                  </div>
                  <div className={styles.muted}>
                    Started:{' '}
                    {formatTimestamp(lastRun.started || lastRun.queued)}
                  </div>
                  {progress ? (
                    <>
                      <progress
                        max={progress.total || 1}
                        value={progress.total ? progress.checked : 1}
                        className={styles.progress}
                      />
                      <div className={styles.status}>
                        <strong>
                          {progress.checked} / {progress.total} checked
                        </strong>
                        <span>{percentComplete}%</span>
                      </div>
                      <div className={styles.muted}>
                        Current: {progress.title}
                      </div>
                      <div className={styles.muted}>
                        {isPreview
                          ? 'Titles with candidates'
                          : 'Downloads queued'}
                        : {progress.candidates}
                      </div>
                    </>
                  ) : (
                    <p className={styles.muted}>
                      {lastRun.message || 'Awaiting progress data.'}
                    </p>
                  )}
                  {(liveProgress?.indexerFailures ?? 0) > 0 ? (
                    <p className={styles.warning}>
                      {liveProgress?.indexerFailures} indexer requests failed.
                      Dry Run findings may be incomplete; inspect errors before
                      optimizing.
                    </p>
                  ) : null}
                  {liveProgress?.stopRequested && liveProgress?.running ? (
                    <p className={styles.muted}>
                      Stop requested. Waiting for the current search to finish.
                    </p>
                  ) : null}
                  {lastRun.exception ? (
                    <details>
                      <summary>Task error details</summary>
                      <pre className={styles.technical}>
                        {lastRun.exception}
                      </pre>
                    </details>
                  ) : null}
                </>
              )}
              <div className={styles.status}>
                <strong>
                  Current {isMovie ? 'Movies' : 'Series'} usage (
                  {scope === 'all' ? 'monitored' : 'selected'})
                </strong>
                <span>{loading ? 'Loading…' : formatBytes(currentUsage)}</span>
              </div>
              {isPreview && liveProgress?.previewOnly ? (
                <>
                  <div className={styles.status}>
                    <strong>Estimated Potential Savings (Dry Run)</strong>
                    <span>
                      ≈{' '}
                      {formatBytes(
                        liveProgress.estimatedPotentialSavingsBytes ?? 0
                      )}
                    </span>
                  </div>
                  <p className={styles.hint}>
                    Approximate, from the top eligible indexer-advertised
                    release size only, not verified downloads or physical free
                    space. {liveProgress.estimatedFiles ?? 0} files evaluated
                    with known release sizes;{' '}
                    {liveProgress.unknownEstimateFiles ?? 0} unknown.
                    {liveProgress.stoppedEarly
                      ? ' Partial scan: unscanned titles are excluded.'
                      : ''}
                  </p>
                </>
              ) : null}
              <p className={styles.hint}>
                Based on registered media-file sizes, not free disk space.
                {usageUpdatedAt
                  ? ` Refreshed: ${new Date(
                      usageUpdatedAt
                    ).toLocaleTimeString()}`
                  : ''}{' '}
                Dry Run never predicts or changes saved bytes.
              </p>
              {searchResults?.startedUtc &&
              liveProgress?.startedUtc &&
              Date.parse(searchResults.startedUtc) ===
                Date.parse(liveProgress.startedUtc) ? (
                <div className={styles.field}>
                  <h3>Release evaluations</h3>
                  <p className={styles.hint}>
                    {searchResults.totalProcessed} searches completed
                    {' · '} {searchResults.allResults} result rows retained.
                    Failed means an indexer or search error, not a release
                    excluded by your profiles. A title with eligible releases
                    and a partial indexer failure appears under Failed, so it
                    cannot be mistaken for a complete search.
                    {searchResults.resultsTruncated
                      ? ' The server reached its result-retention limit; ' +
                        'additional titles were still scanned.'
                      : ''}
                  </p>
                  <div className={styles.findingsTotals}>
                    <div>
                      <strong>{searchResults.categoryCounts?.failed ?? 0}</strong>
                      <span>Failed</span>
                    </div>
                    <div>
                      <strong>
                        {searchResults.categoryCounts?.eligible ?? 0}
                      </strong>
                      <span>Eligible</span>
                    </div>
                    <div>
                      <strong>
                        {searchResults.categoryCounts?.notEligible ?? 0}
                      </strong>
                      <span>Not Eligible</span>
                    </div>
                  </div>
                  <OptimizationFindingSection
                    category="failed"
                    label="Failed"
                    description="Search requests or processing failed. These findings are incomplete and may still include otherwise eligible releases."
                    results={failedResults}
                    open={findingsOpen.failed}
                    onToggle={handleFindingsToggle}
                    page={resultsPages.failed}
                    onPageChange={handleFindingsPageChange}
                    activityHeight={activityHeight}
                  />
                  <OptimizationFindingSection
                    category="eligible"
                    label="Eligible"
                    description="At least one release passed the current search, quality, profile, identity and size checks. A downloaded file still needs independent import verification."
                    results={eligibleResults}
                    open={findingsOpen.eligible}
                    onToggle={handleFindingsToggle}
                    page={resultsPages.eligible}
                    onPageChange={handleFindingsPageChange}
                    activityHeight={activityHeight}
                  />
                  <OptimizationFindingSection
                    category="notEligible"
                    label="Not Eligible"
                    description="The search completed without errors, but no releases passed the configured rules. Expand a title to see precise rejection reasons and sample releases when available."
                    results={notEligibleResults}
                    open={findingsOpen.notEligible}
                    onToggle={handleFindingsToggle}
                    page={resultsPages.notEligible}
                    onPageChange={handleFindingsPageChange}
                    activityHeight={activityHeight}
                  />
                  <p className={styles.hint}>
                    Each section has independent pagination and remembers its
                    expanded state per manager. Rejected release samples are
                    bounded; no download links or credentials are displayed.
                    {isPreview
                      ? ' Dry Run only: no media is downloaded or replaced.'
                      : ' Downloads, imports and verified savings appear below.'}
                  </p>
                </div>
              ) : null}
              <div className={styles.metrics}>
                <div>
                  <strong>{outcomes.length}</strong>
                  <span>Grabbed</span>
                </div>
                <div>
                  <strong>{imported}</strong>
                  <span>Imported</span>
                </div>
                <div>
                  <strong>{blocked}</strong>
                  <span>Blocked now</span>
                </div>
                <div>
                  <strong>{failed}</strong>
                  <span>Failed</span>
                </div>
              </div>
              {!isPreview && (liveProgress?.reusedIndexerResponses ?? 0) > 0 ? (
                <p className={styles.hint}>
                  Reused {liveProgress?.reusedIndexerResponses} indexer
                  responses from Dry Run, with current release rules checked
                  again.
                </p>
              ) : null}
              {!isPreview ? (
                <p className={styles.status}>
                  <strong>
                    Verified library size{' '}
                    {verifiedSavings < 0 ? 'increase' : 'saved'} (this run):
                  </strong>
                  <span>{measuredSavingsDisplay}</span>
                </p>
              ) : null}
              <p className={styles.hint}>
                These outcomes are based on recorded download history and the
                current queue. Removed blocked items may no longer be visible.
                Dry Runs never download or import. Verified library savings
                update after confirmed replacements only, when both file sizes
                were recorded. Recycle Bin or backup copies can still occupy
                disk space, so these figures are not the same as physical free
                space.
              </p>
              {outcomes.length ? (
                <div
                  className={styles.entries}
                  style={{ maxHeight: activityHeight }}
                >
                  {outcomes.slice(0, activityRows).map((item, index) => (
                    <details
                      key={(item.downloadId || item.sourceTitle) + index}
                      className={styles.activityItem}
                    >
                      <summary>
                        <span>{item.sourceTitle}</span>
                        <em>{item.state}</em>
                      </summary>
                      <div className={styles.activityDetail}>
                        <p>
                          <strong>Time:</strong> {formatTimestamp(item.date)}
                        </p>
                        <p>
                          <strong>Minimum saving:</strong>{' '}
                          {item.data?.optimizationMinimumSavingsPercent}%
                        </p>
                        <p>
                          <strong>Custom format score at grab:</strong>{' '}
                          {item.data?.customFormatScore ?? 'Not recorded'}
                        </p>
                        <p>
                          <strong>Previous file:</strong>{' '}
                          {item.other?.data?.optimizationOriginalSize
                            ? formatBytes(
                                Number(item.other.data.optimizationOriginalSize)
                              )
                            : 'Size not recorded'}
                        </p>
                        <p>
                          <strong>Imported file:</strong>{' '}
                          {item.other?.data?.optimizationImportedSize
                            ? formatBytes(
                                Number(item.other.data.optimizationImportedSize)
                              )
                            : 'Not imported or size not recorded'}
                        </p>
                        <p>
                          <strong>Saved:</strong>{' '}
                          {item.other?.data?.optimizationSavedBytes != null
                            ? formatBytes(
                                Number(item.other.data.optimizationSavedBytes)
                              )
                            : 'Not measured'}
                        </p>
                        <p>
                          <strong>Previous path:</strong>{' '}
                          {item.other?.data?.optimizationOriginalPath ??
                            'Not recorded'}
                        </p>
                        <p>
                          <strong>Imported path:</strong>{' '}
                          {item.other?.data?.destinationPath ?? 'Not recorded'}
                        </p>
                        <p>
                          <strong>Reason / diagnostic:</strong>{' '}
                          {item.details ||
                            (item.state === 'No final result recorded'
                              ? 'A completed-import result is not recorded and this item is no longer in the current queue.'
                              : 'No detailed reason has been recorded.')}
                        </p>
                      </div>
                    </details>
                  ))}
                </div>
              ) : null}
              {outcomes.length > activityRows ? (
                <p className={styles.hint}>
                  Showing latest {activityRows} of {outcomes.length} results.
                  Change activity row count and height under Settings → UI.
                </p>
              ) : null}
            </details>
          </div>

          <details
            open={runHistoryOpen}
            className={styles.panel}
            aria-label="Optimization run history"
            onToggle={handleToggleHistory}
          >
            <summary className={styles.sectionSummary}>
              <strong>Run history</strong>
              <span className={styles.muted}>
                {commandHistory.length} recent sessions
              </span>
            </summary>
            <div className={styles.controls}>
              <button
                type="button"
                className={styles.secondary}
                disabled={
                  !commandHistory.length ||
                  !!active ||
                  !!liveProgress?.running ||
                  clearingHistory
                }
                title={
                  active || liveProgress?.running
                    ? 'Cannot clear while a Library Optimize run is active'
                    : "Remove only this manager's Library Optimize run records"
                }
                onClick={openClearHistory}
              >
                Clear History
              </button>
            </div>
            {clearHistoryError ? (
              <p className={styles.warning}>{clearHistoryError}</p>
            ) : null}
            <p className={styles.hint}>
              Recent server-recorded optimization sessions, separate for
              {isMovie ? ' Movies' : ' Series'}. Dry Runs do not queue files.
              Results are provisional until imports finish.
            </p>
            {commandHistory.length ? (
              commandHistory.slice(0, 20).map((command) => (
                <details key={command.id} className={styles.historyItem}>
                  <summary>
                    <span>
                      {formatTimestamp(command.started || command.queued)}
                    </span>
                    <strong>{command.status}</strong>
                    <span>
                      {(command.body as unknown as { previewOnly?: boolean })
                        .previewOnly
                        ? 'Dry Run'
                        : 'Optimize'}
                    </span>
                  </summary>
                  <div className={styles.activityDetail}>
                    <p>{command.message || 'No summary recorded.'}</p>
                    <p>
                      <strong>Finished:</strong>{' '}
                      {formatTimestamp(command.ended)}
                    </p>
                    {command.exception ? (
                      <pre className={styles.technical}>
                        {command.exception}
                      </pre>
                    ) : null}
                  </div>
                </details>
              ))
            ) : (
              <p className={styles.muted}>
                No completed or active sessions retained.
              </p>
            )}
          </details>
          <ConfirmModal
            isOpen={isClearHistoryOpen}
            kind={kinds.DANGER}
            title="Clear Library Optimize history?"
            message={`Clear only the ${
              isMovie ? 'Movies' : 'Series'
            } optimization run history? Other manager runs, downloads, queues, blocklists, media and system logs stay untouched.`}
            confirmLabel="Clear History"
            onConfirm={confirmClearHistory}
            onCancel={closeClearHistory}
          />
        </div>
      </PageContentBody>
    </PageContent>
  );
}

function SeriesOptimizePage() {
  // This page intentionally polls registered library sizes while it is open.
  // The normal catalogue caches are longer lived and can be stale during imports.
  const {
    data: series = [],
    isLoading,
    dataUpdatedAt,
  } = useApiQuery<Series[]>({
    path: '/series',
    queryOptions: { refetchInterval: 5000, staleTime: 0 },
  });
  const queue = useApiQuery<SeriesQueueResponse>({
    path: '/queue',
    queryParams: { page: 1, pageSize: 250 },
    queryOptions: { refetchInterval: 10000 },
  });
  const history = useApiQuery<SeriesHistoryResponse>({
    path: '/history',
    queryParams: {
      page: 1,
      pageSize: 500,
      sortKey: 'date',
      sortDirection: 'descending',
    },
    queryOptions: { refetchInterval: 5000 },
  });

  const entries = series.map((item) => ({
    id: item.id,
    title: item.title,
    monitored: item.monitored,
    hasImportedFiles: (item.statistics?.episodeFileCount ?? 0) > 0,
    sizeOnDisk: item.statistics?.sizeOnDisk ?? 0,
  }));

  return (
    <LibraryOptimizeContent
      manager="series"
      entries={entries}
      queue={queue.data?.records ?? []}
      history={(history.data?.records ?? []).map((item) => ({
        date: item.date,
        downloadId: item.downloadId,
        sourceTitle: item.sourceTitle,
        eventType: item.eventType,
        data: item.data as unknown as Record<string, string>,
      }))}
      loading={isLoading}
      usageUpdatedAt={dataUpdatedAt}
    />
  );
}

function MoviesOptimizePage() {
  const {
    data: movies = [],
    isLoading,
    dataUpdatedAt,
  } = useApiQuery<Movie[]>({
    apiRoot: '/api/v3',
    path: '/movie',
    queryOptions: { refetchInterval: 5000, staleTime: 0 },
  });
  const queue = useMovieQueue();
  const history = useApiQuery<MovieHistoryItem[]>({
    apiRoot: '/api/v3',
    path: '/movie/history',
    queryOptions: { refetchInterval: 5000 },
  });

  const entries = movies.map((item) => ({
    id: item.id,
    title: item.title,
    monitored: item.monitored,
    hasImportedFiles: (item.movieFileCount ?? 0) > 0,
    sizeOnDisk: item.sizeOnDisk ?? 0,
  }));

  return (
    <LibraryOptimizeContent
      manager="movie"
      entries={entries}
      queue={queue.data ?? []}
      history={(history.data ?? []).map((item) => ({
        date: item.date,
        downloadId: item.downloadId,
        sourceTitle: item.sourceTitle,
        eventType: item.eventType,
        data: item.data,
      }))}
      loading={isLoading}
      usageUpdatedAt={dataUpdatedAt}
    />
  );
}

function LibraryOptimizePage({ manager }: { manager: OptimizationManager }) {
  return manager === 'series' ? <SeriesOptimizePage /> : <MoviesOptimizePage />;
}

export default LibraryOptimizePage;
