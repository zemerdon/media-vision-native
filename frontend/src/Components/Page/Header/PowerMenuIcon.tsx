import React from 'react';
import { normalisePowerStyle, PowerIconStyle } from 'Settings/UI/uiBranding';
import styles from './PowerMenuIcon.css';

interface Props {
  styleName: PowerIconStyle;
}

function PowerMenuIcon({ styleName }: Props) {
  const safeStyle = normalisePowerStyle(styleName);
  return (
    <span
      className={`${styles.powerIcon} ${styles[safeStyle]}`}
      aria-hidden={true}
    >
      <svg
        className={styles.powerSvg}
        viewBox="0 0 32 32"
        width="25"
        height="25"
        fill="none"
        xmlns="http://www.w3.org/2000/svg"
      >
        <path
          d="M16 3.6v13.2M9.4 7.3a12 12 0 1 0 13.2 0"
          stroke="currentColor"
          strokeWidth="2.6"
          strokeLinecap="round"
          strokeLinejoin="round"
        />
        {safeStyle === 'dualRing' ? (
          <circle
            cx="16"
            cy="16"
            r="15"
            stroke="currentColor"
            strokeOpacity=".55"
            strokeWidth="1"
          />
        ) : null}
      </svg>
    </span>
  );
}

export default PowerMenuIcon;
