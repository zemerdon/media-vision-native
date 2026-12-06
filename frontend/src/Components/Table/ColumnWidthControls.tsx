import React, { useCallback } from 'react';
import styles from './ColumnWidthControls.css';

interface ColumnWidthControlsProps {
  name: string;
  width: number;
  minWidth?: number;
  maxWidth?: number;
  onCommit: (width: number) => void;
}

/** Accessible, non-draggable, 10px column width controls for both import managers. */
function ColumnWidthControls({
  name,
  width,
  minWidth = 80,
  maxWidth = 2500,
  onCommit,
}: ColumnWidthControlsProps) {
  const changeWidth = useCallback(
    (delta: number) => {
      onCommit(Math.min(maxWidth, Math.max(minWidth, width + delta)));
    },
    [maxWidth, minWidth, onCommit, width]
  );

  const decrease = useCallback(
    (event: React.MouseEvent<HTMLButtonElement>) => {
      event.stopPropagation();
      changeWidth(-10);
    },
    [changeWidth]
  );

  const increase = useCallback(
    (event: React.MouseEvent<HTMLButtonElement>) => {
      event.stopPropagation();
      changeWidth(10);
    },
    [changeWidth]
  );

  return (
    <span
      className={styles.controls}
      role="group"
      aria-label={`${name} column width`}
    >
      <button
        className={styles.arrow}
        type="button"
        aria-label={`Narrow ${name} column by 10 pixels`}
        title={`Narrow ${name} column by 10px`}
        disabled={width <= minWidth}
        onClick={decrease}
      >
        <svg aria-hidden={true} viewBox="0 0 20 20" width="16" height="16">
          <path
            d="M14.5 10H5.5m4-4-4 4 4 4"
            fill="none"
            stroke="currentColor"
            strokeWidth="1.8"
            strokeLinecap="round"
            strokeLinejoin="round"
          />
        </svg>
      </button>
      <button
        className={styles.arrow}
        type="button"
        aria-label={`Widen ${name} column by 10 pixels`}
        title={`Widen ${name} column by 10px`}
        disabled={width >= maxWidth}
        onClick={increase}
      >
        <svg aria-hidden={true} viewBox="0 0 20 20" width="16" height="16">
          <path
            d="M5.5 10h9m-4-4 4 4-4 4"
            fill="none"
            stroke="currentColor"
            strokeWidth="1.8"
            strokeLinecap="round"
            strokeLinejoin="round"
          />
        </svg>
      </button>
    </span>
  );
}

export default ColumnWidthControls;
