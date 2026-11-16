import React, { useMemo } from 'react';
import { getBriefReleaseBullets } from './updateNotes';
import styles from './UpdateReleaseNotes.css';

interface UpdateReleaseNotesProps {
  notes: string;
}

/**
 * All component release notes use concise, escaped, one-change-per-bullet
 * summaries. Full original notes remain available in the release feed.
 */
function UpdateReleaseNotes({ notes }: UpdateReleaseNotesProps) {
  const bullets = useMemo(() => getBriefReleaseBullets(notes), [notes]);

  return (
    <section className={styles.container} aria-label="Release notes">
      <ul className={styles.notes}>
        {bullets.map((bullet, index) => (
          <li key={index}>{bullet}</li>
        ))}
      </ul>
    </section>
  );
}

export default UpdateReleaseNotes;
