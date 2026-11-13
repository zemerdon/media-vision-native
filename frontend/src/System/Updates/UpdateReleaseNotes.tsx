import React, { useCallback, useEffect, useId, useMemo, useState } from 'react';
import { getReleaseNotesPreview } from './updateNotes';
import styles from './UpdateReleaseNotes.css';

interface UpdateReleaseNotesProps {
  notes: string;
}

/**
 * Render release notes entirely inside Updates, without external links.
 * Remote text is escaped by React. Long notes expand in place.
 */
function UpdateReleaseNotes({ notes }: UpdateReleaseNotesProps) {
  const [isExpanded, setIsExpanded] = useState(false);
  const notesId = useId();
  const preview = useMemo(() => getReleaseNotesPreview(notes), [notes]);

  useEffect(() => {
    setIsExpanded(false);
  }, [notes]);

  const handleToggle = useCallback(() => {
    setIsExpanded((value) => !value);
  }, []);

  const visibleNotes = isExpanded
    ? notes.replace(/\r\n?/g, '\n').trim()
    : preview.text;

  return (
    <section className={styles.container} aria-label="Release notes">
      <strong className={styles.title}>Release notes</strong>
      <div id={notesId} className={styles.notes}>
        {visibleNotes.split('\n').map((line, index) => {
          const text = line.trim();

          if (!text) {
            return <div key={index} className={styles.blankLine} />;
          }

          if (/^#{1,6}\s+/.test(text)) {
            return (
              <h4 key={index} className={styles.heading}>
                {text.replace(/^#+\s+/, '')}
              </h4>
            );
          }

          if (/^[-*]\s+/.test(text)) {
            return (
              <div key={index} className={styles.bullet}>
                {'\u2022 '}
                {text.substring(2)}
              </div>
            );
          }

          return (
            <p key={index} className={styles.paragraph}>
              {line}
            </p>
          );
        })}
      </div>
      {preview.hasMore ? (
        <button
          type="button"
          className={styles.toggle}
          aria-controls={notesId}
          aria-expanded={isExpanded}
          aria-label={
            isExpanded ? 'Show less release notes' : 'Show more release notes'
          }
          onClick={handleToggle}
        >
          {isExpanded ? 'Less' : 'More'}
        </button>
      ) : null}
    </section>
  );
}

export default UpdateReleaseNotes;
