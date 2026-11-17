import React from 'react';
import styles from './LibraryImportSummary.css';

interface LibraryImportSummaryProps {
  total: number;
  matched: number;
  searched: number;
  selected: number;
}

/** Identical totals presentation across the independent import managers. */
function LibraryImportSummary({
  total,
  matched,
  searched,
  selected,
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
        <strong>{Math.max(0, total - matched)}</strong> unmatched
      </span>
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
