import React from 'react';
import styles from './ImportExistingDatabasePanel.css';

interface Props {
  manager: 'Sonarr' | 'Radarr';
  onPress: () => void;
  showAction?: boolean;
}

function ImportExistingDatabasePanel({ manager, onPress, showAction = true }: Props) {
  return (
    <section className={styles.panel} aria-label="Import Existing Database">
      <div className={styles.copy}>
        <h2>Import Existing Database</h2>
        <p>
          Moving from {manager}? Import a backup ZIP or extracted SQLite
          database. Review exactly which library records, profiles, filters and
          supported settings to transfer before committing any changes.
        </p>
        <p>
          Media Vision creates a backup first. The other manager and all actual
          media files remain untouched.
        </p>
      </div>
      {showAction && (
        <div className={styles.actionRow}>
          <button type="button" className={styles.action} onClick={onPress}>
            Import {manager} Database
          </button>
        </div>
      )}
    </section>
  );
}

export default ImportExistingDatabasePanel;
