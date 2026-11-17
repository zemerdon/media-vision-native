import React, { useCallback, useState } from 'react';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import useSystemStatus from 'System/Status/useSystemStatus';
import { urlBase } from 'Utilities/Fetch/fetchJson';
import styles from './SystemAbout.css';

// One official contact address for bugs, help, feedback and feature suggestions.
const SUPPORT_EMAIL = 'media-vision@zemerdon.com';

export default function SystemAbout() {
  const { data } = useSystemStatus();
  const [creating, setCreating] = useState(false);
  const [message, setMessage] = useState('');
  const createSupportArchive = useCallback(async () => {
    if (creating) return;
    setCreating(true);
    setMessage('');

    try {
      const response = await fetch(`${urlBase}/api/v3/system/support/archive`, {
        headers: { 'X-Api-Key': window.MediaVision.apiKey },
        credentials: 'same-origin',
      });
      if (!response.ok) throw new Error('archive unavailable');
      const archive = await response.blob();
      if (!archive.size || archive.size > 2_000_000)
        throw new Error('invalid archive');
      const link = document.createElement('a');
      const objectUrl = URL.createObjectURL(archive);
      link.href = objectUrl;
      link.download = 'media-vision-support.zip';
      document.body.appendChild(link);
      link.click();
      link.remove();
      URL.revokeObjectURL(objectUrl);
      setMessage(
        'Support archive created and downloaded. Please review it before sharing.'
      );
    } catch {
      setMessage(
        'Could not create the support archive. Check the application logs.'
      );
    } finally {
      setCreating(false);
    }
  }, [creating]);
  const version =
    data?.version?.trim() || window.MediaVision.version || 'Unavailable';

  return (
    <PageContent title="About">
      <PageContentBody>
        <div className={styles.container}>
          <section className={styles.card} aria-labelledby="mv-about-title">
            <h2 id="mv-about-title">Media Vision</h2>
            <p>
              A single media-management application with independent Series and
              Movies managers and an optional, separately installed Media Vision
              API.
            </p>
            <div className={styles.details}>
              <span>Installed Core version</span>
              <strong>{version}</strong>
              <span>Update channel</span>
              <strong>Stable</strong>
            </div>
          </section>
          <section className={styles.card} aria-labelledby="mv-support-title">
            <h2 id="mv-support-title">Help, issues and suggestions</h2>
            <p>
              Found a bug, need help, or have an idea to improve Media Vision?
              Please send details or suggestions by email:
            </p>
            <a className={styles.email} href={`mailto:${SUPPORT_EMAIL}`}>
              {SUPPORT_EMAIL}
            </a>
            <p className={styles.hint}>
              When reporting an issue, include your Media Vision version, which
              manager or screen was affected, what you expected, what happened
              and the steps to reproduce it. Never send passwords, API keys,
              authentication tokens or private library data.
            </p>
          </section>
          <section className={styles.card} aria-labelledby="mv-support-archive">
            <h2 id="mv-support-archive">Support archive</h2>
            <p>
              Optionally create a compact diagnostic ZIP to attach when
              reporting an issue. It downloads to your browser, not to anyone
              else.
            </p>
            <div className={styles.archiveFacts}>
              <div>
                <strong>Included</strong>
                <p>
                  Core version, operating system and runtime details, and
                  bounded, automatically redacted recent application and updater
                  logs.
                </p>
              </div>
              <div>
                <strong>Not included</strong>
                <p>
                  API keys, passwords, settings, original raw logs, databases,
                  media files, library inventories, full filesystem paths or
                  other installed applications.
                </p>
              </div>
            </div>
            <p className={styles.hint}>
              Redaction is best-effort, not a guarantee. Open the ZIP and
              inspect its contents before attaching it to an email. Nothing is
              uploaded or emailed automatically.
            </p>
            <button
              type="button"
              className={styles.archiveButton}
              disabled={creating}
              onClick={createSupportArchive}
            >
              {creating
                ? 'Creating archive…'
                : 'Create & Download Support Archive'}
            </button>
            {message && (
              <p className={styles.archiveStatus} role="status">
                {message}
              </p>
            )}
          </section>
        </div>
      </PageContentBody>
    </PageContent>
  );
}
