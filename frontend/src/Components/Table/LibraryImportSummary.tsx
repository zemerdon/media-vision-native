import React from 'react';
import styles from './LibraryImportSummary.css';

interface LibraryImportSummaryProps {
  total: number;
  matched: number;
  searched: number;
  selected: number;
  review?: number;
  failed?: number;
  unmatched?: number;
}

/** Identical totals presentation across the independent import managers. */
function LibraryImportSummary({
  total,
  matched,
  searched,
  selected,
  review,
  failed,
  unmatched,
}: LibraryImportSummaryProps) {
  return (
    <div role="status" className={styles.summary}>
      <span>
        <strong>{total}</strong> total
      </span>
      <span>
        <strong>{matched}</strong> matched
      </span>
      <span>
        <strong>{unmatched ?? Math.max(0, total - matched)}</strong> unmatched
      </span>
      {review !== undefined && (
        <>
          <span>
            <strong>{review}</strong> review
          </span>
          <span>
            <strong>{failed ?? 0}</strong> failed
          </span>
          <span>
            <strong>{Math.max(0, total - searched)}</strong> unprocessed
          </span>
        </>
      )}
      <span>
        <strong>{searched}</strong> searched
      </span>
      <span>
        <strong>{selected}</strong> selected
      </span>
    </div>
  );
}

export default LibraryImportSummary;
