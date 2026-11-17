import React from 'react';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import styles from './RssGapRecoveryHistory.css';

interface RecoveryRecord {
  id: number;
  indexerName: string;
  gapStartUtc: string;
  gapEndUtc: string;
  startedAtUtc: string;
  status: string;
  searched: number;
  found: number;
  queued: number;
  error: string;
}

interface Props {
  apiRoot?: string;
  path: string;
}

function RssGapRecoveryHistory({ apiRoot, path }: Props) {
  const { data, isFetching, isError } = useApiQuery<RecoveryRecord[]>({
    apiRoot,
    path,
    queryOptions: { refetchInterval: 60000 },
  });

  return (
    <section className={styles.history} aria-label="RSS Gap Recovery Activity">
      <h4>Recent RSS Gap Recovery</h4>
      <p className={styles.description}>
        Recent manager-specific recovery attempts. Searches do not guarantee
        complete coverage of missed RSS releases.
      </p>
      {isError ? <p>Recovery history is temporarily unavailable.</p> : null}
      {isFetching && !data ? <p>Loading recovery history…</p> : null}
      {data?.length === 0 ? <p>No recovery attempts recorded yet.</p> : null}
      {data?.length ? (
        <div className={styles.scroll}>
          <table className={styles.table}>
            <thead>
              <tr>
                <th scope="col">When</th>
                <th scope="col">Indexer</th>
                <th scope="col">Gap</th>
                <th scope="col">Status</th>
                <th scope="col">Searched</th>
                <th scope="col">Eligible</th>
                <th scope="col">Queued</th>
              </tr>
            </thead>
            <tbody>
              {data.map((record) => (
                <tr key={record.id}>
                  <td>{new Date(record.startedAtUtc).toLocaleString()}</td>
                  <td>{record.indexerName}</td>
                  <td>
                    {Math.max(
                      0,
                      Math.round(
                        (new Date(record.gapEndUtc).getTime() -
                          new Date(record.gapStartUtc).getTime()) /
                          60000
                      )
                    )}{' '}
                    min
                  </td>
                  <td>{record.status}</td>
                  <td>{record.searched}</td>
                  <td>{record.found}</td>
                  <td>{record.queued}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}
    </section>
  );
}

export default RssGapRecoveryHistory;
