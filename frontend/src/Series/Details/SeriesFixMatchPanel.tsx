import React, { useMemo, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import styles from 'AddSeries/ImportSeries/SeriesIdentityReconciliationPage.css';

const API_ROOT = '/api/v3';
const API = '/series/identity-reconciliation';

interface Candidate {
  title: string;
  imdbId?: string;
  year?: number;
  metadataSource: string;
  seasons?: { seasonNumber: number }[];
}
interface FixMatchRequest {
  seriesId: number;
  expectedImdbId?: string;
  verifiedImdbId: string;
  confirm: boolean;
}
interface FixMatchResult {
  seriesId: number;
  originalImdbId?: string;
  verifiedImdbId: string;
  title: string;
  imdbStartYear: number;
  message: string;
}
interface Props {
  seriesId: number;
  title: string;
  tvdbId: number;
  imdbId?: string;
  onSaved?: (result: FixMatchResult) => void;
  onClose?: () => void;
}

/** Explicit manual Series parent fix shared by the queue and detail header. */
function SeriesFixMatchPanel({
  seriesId, title, tvdbId, imdbId, onSaved, onClose,
}: Props) {
  const queryClient = useQueryClient();
  const [term, setTerm] = useState(title);
  const [search, setSearch] = useState('');
  const [selectedId, setSelectedId] = useState('');
  const [message, setMessage] = useState('');

  const lookup = useApiQuery<Candidate[]>({
    path: '/series/lookup',
    queryParams: { term: search, importMode: true },
    queryOptions: {
      enabled: !!search, staleTime: 0, retry: false,
      refetchOnWindowFocus: false,
    },
  });
  const choices = useMemo(() => (lookup.data ?? [])
    .filter((item) => item.metadataSource === 'imdb' &&
      /^tt\d{7,12}$/i.test(item.imdbId ?? '')), [lookup.data]);
  const chosen = choices.find((item) => item.imdbId === selectedId);

  const save = useApiMutation<FixMatchResult, FixMatchRequest>({
    path: API + '/fix-match',
    apiRoot: API_ROOT,
    method: 'POST',
    mutationOptions: {
      onSuccess: (result) => {
        setMessage(result.message);
        setSelectedId('');
        queryClient.invalidateQueries({ queryKey: [API_ROOT, API] });
        queryClient.invalidateQueries({ queryKey: [API_ROOT, API + '/bulk/progress'] });
        queryClient.invalidateQueries({ queryKey: [API_ROOT, API + '/bulk/results'] });
        queryClient.invalidateQueries({ queryKey: [API_ROOT, API + '/preview'] });
        queryClient.invalidateQueries({ queryKey: ['/series'] });
        onSaved?.(result);
      },
    },
  });

  const doSearch = () => {
    const query = term.trim();
    if (!query) return;
    setSelectedId('');
    setMessage('');
    if (search === query) lookup.refetch();
    else setSearch(query);
  };

  return (
    <div className={styles.fixPanel}>
      <div className={styles.sectionHeader}>
        <h3>Fix Series IMDb title</h3>
        {onClose ? <button type="button" onClick={onClose}>Close</button> : null}
      </div>
      <p className={styles.hint}>
        <strong>{title}</strong> · TVDB {tvdbId || 'not set'} ·
        {' '}IMDb {imdbId || 'not set'}. Choose the correct IMDb Series.
        Manual title and release-year differences do not block your choice.
        Episode IDs, file links, monitoring and existing mappings remain unchanged.
      </p>
      <div className={styles.fixControls}>
        <label>
          Search IMDb Series
          <input value={term}
            aria-label="Search IMDb Series"
            placeholder="Official Series title or IMDb ID"
            onChange={(event) => setTerm(event.target.value)}
            onKeyDown={(event) => {
              if (event.key === 'Enter') doSearch();
            }} />
        </label>
        <button type="button" disabled={!term.trim() || lookup.isFetching}
          onClick={doSearch}>
          {lookup.isFetching ? 'Searching…' : 'Search IMDb'}
        </button>
      </div>
      {lookup.error ? (
        <p className={styles.hint} role="alert">
          IMDb search is unavailable. No Series record was changed.
        </p>
      ) : null}
      {search && lookup.isFetched && !lookup.isFetching ? (
        <label className={styles.fixCandidate}>
          IMDb Series candidates
          <select value={selectedId} aria-label="IMDb Series candidates"
            onChange={(event) => setSelectedId(event.target.value)}>
            <option value="">Select the correct IMDb Series</option>
            {choices.map((item) => (
              <option key={item.imdbId} value={item.imdbId}>
                {item.title} · {item.year || 'year unknown'} · {item.imdbId}
                {' '}· {item.seasons?.length
                  ? String(item.seasons.length) + ' seasons documented'
                  : 'season inventory unavailable'}
              </option>
            ))}
          </select>
        </label>
      ) : null}
      {chosen ? (
        <div className={styles.fixDecision}>
          <span>
            Selected: <strong>{chosen.title}</strong> ·
            {' '}{chosen.year || 'year unknown'} · {chosen.imdbId}
          </span>
          <button type="button" className={styles.primaryButton}
            disabled={save.isPending || !chosen.imdbId}
            onClick={() => {
              if (chosen.imdbId) {
                save.mutate({
                  seriesId,
                  expectedImdbId: imdbId,
                  verifiedImdbId: chosen.imdbId,
                  confirm: true,
                });
              }
            }}>
            {save.isPending ? 'Saving…' : 'Use This IMDb Series'}
          </button>
        </div>
      ) : null}
      {save.error ? (
        <p className={styles.hint} role="alert">
          {save.error.message || 'The IMDb correction could not be saved.'}
          {' '}No episode IDs or media files were changed.
        </p>
      ) : null}
      {message ? <p className={styles.hint} role="status">{message}</p> : null}
    </div>
  );
}

export default SeriesFixMatchPanel;
