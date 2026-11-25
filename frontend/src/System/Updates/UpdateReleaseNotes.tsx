import React, { useMemo } from 'react';
import {
  getConsolidatedReleaseHighlights,
  getFormattedReleaseNotes,
} from './updateNotes';
import styles from './UpdateReleaseNotes.css';

interface UpdateReleaseNotesProps {
  notes: string;
  summary?: boolean;
}

// Markdown/HTML text is parsed into safe React text and formatting nodes.
// No external source HTML is ever injected into the application.
function inlineText(text: string) {
  const chunks = text.split(/(\*\*[^*]+\*\*|`[^`]+`|\[[^\]]+\]\([^)]+\))/g);

  return chunks.map((chunk, index) => {
    if (chunk.startsWith('**') && chunk.endsWith('**')) {
      return <strong key={index}>{chunk.slice(2, -2)}</strong>;
    }

    if (chunk.startsWith('`') && chunk.endsWith('`')) {
      return <code key={index}>{chunk.slice(1, -1)}</code>;
    }

    const link = chunk.match(/^\[([^\]]+)\]\([^)]+\)$/);
    return link ? <span key={index}>{link[1]}</span> : chunk;
  });
}

function UpdateReleaseNotes({
  notes,
  summary = false,
}: UpdateReleaseNotesProps) {
  const blocks = useMemo(() => getFormattedReleaseNotes(notes), [notes]);
  const highlights = useMemo(
    () => getConsolidatedReleaseHighlights(notes),
    [notes]
  );

  if (summary) {
    return (
      <section
        className={styles.summaryContainer}
        aria-label="Release highlights"
      >
        <ul className={styles.highlights}>
          {highlights.map((item, itemIndex) => (
            <li key={itemIndex}>{inlineText(item)}</li>
          ))}
        </ul>
        <details className={styles.fullNotes}>
          <summary>Read full release notes</summary>
          <div className={styles.fullNotesContent}>
            <UpdateReleaseNotes notes={notes} />
          </div>
        </details>
      </section>
    );
  }

  return (
    <section className={styles.container} aria-label="Release notes">
      {blocks.map((block, index) => {
        if (block.kind === 'heading') {
          return (
            <h4 key={index} className={styles.heading}>
              {inlineText(block.text)}
            </h4>
          );
        }

        if (block.kind === 'list') {
          return (
            <ul key={index} className={styles.notes}>
              {block.items.map((item, itemIndex) => (
                <li key={itemIndex}>{inlineText(item)}</li>
              ))}
            </ul>
          );
        }

        return (
          <p key={index} className={styles.paragraph}>
            {inlineText(block.text)}
          </p>
        );
      })}
    </section>
  );
}

export default UpdateReleaseNotes;
