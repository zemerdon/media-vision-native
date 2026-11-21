import { useQueryClient } from '@tanstack/react-query';
import React, { useCallback, useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import SpinnerButton from 'Components/Link/SpinnerButton';
import Menu from 'Components/Menu/Menu';
import MenuContent from 'Components/Menu/MenuContent';
import MenuItem from 'Components/Menu/MenuItem';
import fetchJson, { urlBase } from 'Utilities/Fetch/fetchJson';
import styles from './SeriesBulkMetadataChangeAction.css';

const BATCH_SIZE = 10;
const route = `${urlBase}/api/v3/series/metadata-conversion/bulk/change`;
type Target = 0 | 1;
type Status = 'converted' | 'already' | 'blocked' | 'uncertain';

interface ChangeResult {
  seriesId: number;
  status: Status;
  error?: string;
  preview?: {
    title?: string;
    blockers?: string[];
  };
}

interface Props {
  selectedIds: number[];
  isDisabled: boolean;
}

function SeriesBulkMetadataChangeAction({ selectedIds, isDisabled }: Props) {
  const queryClient = useQueryClient();
  const [running, setRunning] = useState(false);
  const [targetName, setTargetName] = useState('');
  const [completed, setCompleted] = useState(0);
  const [total, setTotal] = useState(0);
  const [results, setResults] = useState<ChangeResult[]>([]);
  const active = useRef(true);
  const busy = useRef(false);

  useEffect(() => {
    active.current = true;

    return () => {
      // No more batches after leaving selection mode. An in-flight batch
      // may have committed, so it must not be retried automatically.
      active.current = false;
    };
  }, []);

  const changeSource = useCallback(
    async (targetSource: Target) => {
      if (busy.current || selectedIds.length === 0) {
        return;
      }

      // Freeze selection when the user chooses a provider.
      const ids = [...new Set(selectedIds)];
      busy.current = true;
      setRunning(true);
      setTargetName(targetSource === 1 ? 'IMDb' : 'TheTVDB');
      setCompleted(0);
      setTotal(ids.length);
      setResults([]);
      const collected: ChangeResult[] = [];

      try {
        for (let i = 0; i < ids.length && active.current; i += BATCH_SIZE) {
          const batch = ids.slice(i, i + BATCH_SIZE);

          try {
            const response = await fetchJson<
              ChangeResult[],
              {
                seriesIds: number[];
                targetSource: Target;
              }
            >({
              path: route,
              method: 'POST',
              headers: { 'X-Api-Key': window.MediaVision.apiKey },
              body: { seriesIds: batch, targetSource },
            });

            if (
              !Array.isArray(response) ||
              response.length !== batch.length ||
              response.some(
                (row, index) =>
                  row.seriesId !== batch[index] ||
                  !['converted', 'already', 'blocked'].includes(row.status)
              )
            ) {
              throw new Error('Unexpected bulk conversion response');
            }

            collected.push(...response);
          } catch {
            // A lost reply could follow a successful conversion. Never
            // automatically retry an uncertain row.
            collected.push(
              ...batch.map((seriesId) => ({
                seriesId,
                status: 'uncertain' as const,
                error: 'Result uncertain. Reload the library before retrying.',
              }))
            );
          }

          if (active.current) {
            setResults([...collected]);
            setCompleted(collected.length);
          }
        }
      } finally {
        try {
          await queryClient.invalidateQueries({ queryKey: ['/series'] });
        } catch {
          // A failed refresh cannot justify repeating a write.
        }

        busy.current = false;

        if (active.current) {
          setRunning(false);
        }
      }
    },
    [selectedIds, queryClient]
  );

  const changeToImdb = useCallback(() => changeSource(1), [changeSource]);
  const changeToTvdb = useCallback(() => changeSource(0), [changeSource]);

  const changed = results.filter((row) => row.status === 'converted').length;
  const already = results.filter((row) => row.status === 'already').length;
  const skipped = results.filter(
    (row) => row.status === 'blocked' || row.status === 'uncertain'
  );
  const reported = skipped.slice(0, 25);

  return (
    <>
      <Menu enforceMaxHeight={false}>
        <SpinnerButton isSpinning={running} isDisabled={isDisabled || running}>
          Change Metadata Source
        </SpinnerButton>
        <MenuContent>
          <MenuItem onPress={changeToImdb}>Change selected to IMDb</MenuItem>
          <MenuItem onPress={changeToTvdb}>Change selected to TheTVDB</MenuItem>
        </MenuContent>
      </Menu>

      {total > 0 ? (
        <div className={styles.status} role="status" aria-live="polite">
          {running ? 'Changing to ' : 'Finished changing to '}
          {targetName}: {completed}/{total} processed. {changed} changed,{' '}
          {already} already set, {skipped.length} skipped/uncertain.
          {skipped.length > 0 && targetName === 'TheTVDB' ? (
            <Link to="/add/import/tvdb-titles">Manage TVDb Titles</Link>
          ) : null}
          {skipped.length > 0 ? (
            <details className={styles.details}>
              <summary>Reasons ({skipped.length})</summary>
              <div className={styles.reasons}>
                {reported.map((row) => (
                  <div key={row.seriesId}>
                    {row.preview?.title || `Series #${row.seriesId}`}:&nbsp;
                    {row.preview?.blockers?.join('; ') ||
                      row.error ||
                      'Identity not verified'}
                  </div>
                ))}
                {skipped.length > reported.length ? (
                  <div>
                    {skipped.length - reported.length} more skipped. Inspect
                    individual Series if needed.
                  </div>
                ) : null}
              </div>
            </details>
          ) : null}
        </div>
      ) : null}
    </>
  );
}

export default SeriesBulkMetadataChangeAction;
