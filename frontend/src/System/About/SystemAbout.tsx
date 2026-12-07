import React, { useEffect, useState } from 'react';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import { apiGet, asObject, getStatus } from 'MvApi/apiClient';
import useSystemStatus from 'System/Status/useSystemStatus';
import formatAppVersion from 'Utilities/String/formatAppVersion';
import styles from './SystemAbout.css';

// One official contact address for bugs, help, feedback and feature suggestions.
const SUPPORT_EMAIL = 'media-vision@zemerdon.com';
const FORUM_URL = 'https://media-vision.zemerdon.com/';

export default function SystemAbout() {
  const { data } = useSystemStatus();
  const version = formatAppVersion(
    data?.version?.trim() || window.MediaVision.version || 'Unavailable'
  );
  const [components, setComponents] = useState({
    connected: false,
    api: 'Not connected',
    artwork: 'Unavailable',
    artworkState: 'Not connected',
  });

  useEffect(() => {
    let active = true;

    async function discover() {
      try {
        const status = await getStatus();

        if (!status.connected) {
          if (active) {
            setComponents({
              connected: false,
              api: status.configured ? 'Unavailable' : 'Not configured',
              artwork: 'Unavailable',
              artworkState: 'Not connected',
            });
          }

          return;
        }

        const [releases, artwork] = await Promise.allSettled([
          apiGet('backup/components').catch(() => apiGet('updates')),
          apiGet('artwork/status'),
        ]);
        const release =
          releases.status === 'fulfilled' ? asObject(releases.value) : {};
        const addon =
          artwork.status === 'fulfilled' ? asObject(artwork.value) : {};

        let artworkVersion = 'Unavailable';
        let artworkState = 'Unable to read status';

        if (artwork.status === 'fulfilled') {
          artworkVersion = 'Not installed';
          artworkState = 'Not installed';

          if (addon.installed) {
            artworkVersion =
              typeof addon.version === 'string'
                ? formatAppVersion(addon.version)
                : 'Unavailable';
            artworkState = addon.healthy ? 'Healthy' : 'Needs attention';
          }
        }

        if (active) {
          setComponents({
            connected: true,
            api:
              typeof release.installedVersion === 'string'
                ? formatAppVersion(release.installedVersion)
                : 'Unavailable',
            artwork: artworkVersion,
            artworkState,
          });
        }
      } catch {
        if (active) {
          setComponents({
            connected: false,
            api: 'Unavailable',
            artwork: 'Unavailable',
            artworkState: 'Connection unavailable',
          });
        }
      }
    }

    discover().catch(() => undefined);

    return () => {
      active = false;
    };
  }, []);

  return (
    <PageContent title="About">
      <PageContentBody>
        <div className={styles.container}>
          <header className={styles.intro}>
            <h2 data-mv-heading="page">Media Vision</h2>
            <p>
              A single media-management application with independent Series and
              Movies managers and an optional, separately installed Media Vision
              API.
            </p>
          </header>

          <section className={styles.section} aria-labelledby="mv-about-title">
            <h3 data-mv-heading="section" id="mv-about-title">
              Application
            </h3>
            <div className={styles.stats}>
              <div className={styles.stat}>
                <span>Installed Core version</span>
                <strong>{version}</strong>
              </div>
              <div className={styles.stat}>
                <span>Media Vision API</span>
                <strong>{components.api}</strong>
                <small>
                  {components.connected ? 'Connected' : 'Independent service'}
                </small>
              </div>
              <div className={styles.stat}>
                <span>MVArtwork</span>
                <strong>{components.artwork}</strong>
                <small>{components.artworkState}</small>
              </div>
              <div className={styles.stat}>
                <span>Update channel</span>
                <strong>{data?.branch || 'Unavailable'}</strong>
              </div>
              <div className={styles.stat}>
                <span>Platform</span>
                <strong>{data?.osName || 'Unavailable'}</strong>
                <small>
                  {data?.isContainerized
                    ? 'Containerized'
                    : 'Native installation'}
                </small>
              </div>
              <div className={styles.stat}>
                <span>Runtime</span>
                <strong>{data?.runtimeName || 'Unavailable'}</strong>
                <small>{data?.runtimeVersion || 'Version unavailable'}</small>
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
            <h3 data-mv-heading="section" id="mv-support-title">
              Help &amp; documentation
            </h3>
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
            <h3 data-mv-heading="section" id="mv-credits-title">
              Credits
            </h3>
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
