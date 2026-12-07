import React from 'react';
import { Link } from 'react-router-dom';
import styles from './LibraryToolsBar.css';

import './NeonAction.css';

interface Props {
  manager: 'series' | 'movie';
  onImport: () => void;
}

function LibraryToolsBar({ manager, onImport }: Props) {
  const isSeries = manager === 'series';
  return (
    <nav
      className={styles.toolbar}
      aria-label={isSeries ? 'Series library tools' : 'Movie library tools'}
    >
      <div className={styles.brand}>
        <span className={styles.emblem} aria-hidden="true">
          ◇
        </span>
        <div>
          <strong data-mv-heading="section">Library Tools</strong>
          <small>Import and identity management</small>
        </div>
      </div>
      <div className={styles.actions}>
        <button type="button" className="mv-neon-action" onClick={onImport}>
          <span aria-hidden="true">⇩</span> Import{' '}
          {isSeries ? 'Sonarr' : 'Radarr'}
        </button>
        {isSeries ? (
          <>
            <Link className="mv-neon-action" to="/series/titles/imdb">
              ◇ Manage IMDb
            </Link>
            <Link className="mv-neon-action" to="/series/titles/tvdb">
              ▱ Manage TVDb
            </Link>
          </>
        ) : (
          <>
            <Link className="mv-neon-action" to="/movies/titles/imdb">
              ◇ Manage IMDb
            </Link>
            <Link className="mv-neon-action" to="/movies/titles/tmdb">
              ▱ Manage TMDb
            </Link>
            <Link className="mv-neon-action" to="/movies/import/folder-audit">
              <span aria-hidden="true">⌕</span> Folder / Filename Audit
            </Link>
          </>
        )}
      </div>
    </nav>
  );
}

export default LibraryToolsBar;
