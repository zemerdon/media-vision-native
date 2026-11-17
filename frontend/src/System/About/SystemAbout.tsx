import React from 'react';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import useSystemStatus from 'System/Status/useSystemStatus';
import styles from './SystemAbout.css';

// One official contact address for bugs, help, feedback and feature suggestions.
const SUPPORT_EMAIL = 'media-vision@zemerdon.com';
const FORUM_URL = 'https://media-vision.zemerdon.com/';

export default function SystemAbout() {
  const { data } = useSystemStatus();
  const version =
    data?.version?.trim() || window.MediaVision.version || 'Unavailable';

  return (
    <PageContent title="About">
      <PageContentBody>
        <div className={styles.container}>
          <header className={styles.intro}>
            <h2>Media Vision</h2>
            <p>
              A single media-management application with independent Series and
              Movies managers and an optional, separately installed Media Vision
              API.
            </p>
          </header>

          <section className={styles.section} aria-labelledby="mv-about-title">
            <h3 id="mv-about-title">Application</h3>
            <div className={styles.stats}>
              <div className={styles.stat}>
                <span>Installed Core version</span>
                <strong>{version}</strong>
              </div>
              <div className={styles.stat}>
                <span>Update channel</span>
                <strong>Stable</strong>
              </div>
              <div className={styles.stat}>
                <span>Media managers</span>
                <strong>Series &amp; Movies</strong>
                <small>Independently configured</small>
              </div>
            </div>
          </section>

          <section
            className={styles.section}
            aria-labelledby="mv-support-title"
          >
            <h3 id="mv-support-title">Help &amp; documentation</h3>
            <div className={styles.contacts}>
              <div className={styles.contact}>
                <h4>Documentation forum</h4>
                <p>
                  Browse Media Vision installation, migration, usage and
                  advanced reference guides.
                </p>
                <a
                  className={styles.contactLink}
                  href={FORUM_URL}
                  target="_blank"
                  rel="noopener noreferrer"
                  title="Open the Media Vision documentation forum in a new tab"
                >
                  media-vision.zemerdon.com
                  <span aria-hidden="true">↗</span>
                </a>
              </div>
              <div className={styles.contact}>
                <h4>Email support</h4>
                <p>
                  Found a bug, need help or have a suggestion? Email us with the
                  details and the affected manager or page.
                </p>
                <a
                  className={styles.contactLink}
                  href={`mailto:${SUPPORT_EMAIL}`}
                  title="Email Media Vision support"
                >
                  {SUPPORT_EMAIL}
                </a>
              </div>
            </div>
          </section>

          <section
            className={styles.section}
            aria-labelledby="mv-credits-title"
          >
            <h3 id="mv-credits-title">Credits</h3>
            <p className={styles.description}>
              Media Vision acknowledges the open-source work of Sonarr and
              Radarr. Thank you to their maintainers and contributors for the
              foundations of modern Series and Movies management.
            </p>
            <div className={styles.credits}>
              <div className={styles.credit}>
                <h4>Sonarr</h4>
                <p>
                  Open-source TV series management, monitoring and automation.
                </p>
                <a
                  className={styles.contactLink}
                  href="https://github.com/Sonarr/Sonarr"
                  target="_blank"
                  rel="noopener noreferrer"
                  title="Visit the official Sonarr GitHub repository"
                >
                  Sonarr on GitHub
                  <span aria-hidden="true">↗</span>
                </a>
              </div>
              <div className={styles.credit}>
                <h4>Radarr</h4>
                <p>Open-source movie management, monitoring and automation.</p>
                <a
                  className={styles.contactLink}
                  href="https://github.com/Radarr/Radarr"
                  target="_blank"
                  rel="noopener noreferrer"
                  title="Visit the official Radarr GitHub repository"
                >
                  Radarr on GitHub
                  <span aria-hidden="true">↗</span>
                </a>
              </div>
            </div>
            <p className={styles.hint}>
              Media Vision is an independent application, not an official Sonarr
              or Radarr product.
            </p>
          </section>
        </div>
      </PageContentBody>
    </PageContent>
  );
}
