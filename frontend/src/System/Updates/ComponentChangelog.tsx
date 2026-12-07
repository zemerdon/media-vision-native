/* eslint-disable react/jsx-no-bind -- In-place disclosure handlers are scoped to the displayed release. */
import React, { useEffect, useMemo, useState } from 'react';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import formatDate from 'Utilities/Date/formatDate';
import type { CoreChangelogRelease } from './coreChangelog';
import styles from './Updates.css';

interface Props {
  product: string;
  installedVersion: string;
  latestVersion: string;
  releases: CoreChangelogRelease[];
  onClose: () => void;
}

function ComponentChangelog({
  product,
  installedVersion,
  latestVersion,
  releases,
  onClose,
}: Props) {
  const { shortDateFormat } = useUiSettingsValues();
  const [expandedChangelogGroups, setExpandedChangelogGroups] = useState<
    Record<string, boolean>
  >({});
  const [expandedChangelogReleases, setExpandedChangelogReleases] = useState<
    Record<string, boolean>
  >({});
  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') onClose();
    };

    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [onClose]);
  const changelogGroups = useMemo(() => {
    const groups: Array<{
      key: string;
      releases: typeof releases;
    }> = [];

    releases.forEach((release) => {
      const parts = release.version.split('.');
      const key = `v${parts.slice(0, 2).join('.')}.x`;
      let group = groups.find((entry) => entry.key === key);

      if (!group) {
        group = { key, releases: [] };
        groups.push(group);
      }

      group.releases.push(release);
    });
    return groups;
  }, [releases]);

  return (
    <section
      className={styles.changelogInline}
      aria-label={`${product} changelog`}
    >
      <div className={styles.sectionHeading}>
        <div>
          <h3 data-mv-heading="section">{product} changelog</h3>
          <p>{`Installed v${installedVersion} · Latest v${latestVersion}`}</p>
        </div>
        <button
          type="button"
          className={styles.secondaryButton}
          onClick={onClose}
        >
          Close
        </button>
      </div>
      {changelogGroups.length ? (
        changelogGroups.map((group) => {
          const showAll = expandedChangelogGroups[group.key] === true;
          const visible = showAll ? group.releases : group.releases.slice(0, 5);
          return (
            <div key={group.key} className={styles.changelogGroup}>
              <h4>
                {group.key}
                <small>{group.releases.length} releases</small>
              </h4>
              {visible.map((release) => {
                const allItems = [...release.highlights, ...release.more];
                const showFullRelease =
                  expandedChangelogReleases[release.version] === true;
                const visibleItems = showFullRelease
                  ? allItems
                  : release.highlights;
                const hiddenCount = allItems.length - release.highlights.length;
                return (
                  <article
                    key={release.version}
                    className={styles.changelogRelease}
                  >
                    <div className={styles.changelogTitle}>
                      <strong>{`v${release.version}`}</strong>
                      <span>
                        {release.releaseDate &&
                        Number.isFinite(Date.parse(release.releaseDate))
                          ? formatDate(release.releaseDate, shortDateFormat)
                          : 'Date unavailable'}
                      </span>
                    </div>
                    <ul className={styles.changelogHighlights}>
                      {visibleItems.map((highlight, index) => (
                        <li key={index}>{highlight}</li>
                      ))}
                    </ul>
                    {hiddenCount > 0 && (
                      <button
                        type="button"
                        className={styles.changelogPatchMore}
                        aria-expanded={showFullRelease}
                        aria-label={`${
                          showFullRelease ? 'Less' : 'More'
                        } details for v${release.version}`}
                        onClick={() =>
                          setExpandedChangelogReleases((current) => ({
                            ...current,
                            [release.version]: !showFullRelease,
                          }))
                        }
                      >
                        {showFullRelease ? 'Less' : `More (${hiddenCount})`}
                      </button>
                    )}
                  </article>
                );
              })}
              {group.releases.length > 5 && (
                <button
                  type="button"
                  className={styles.changelogMore}
                  aria-expanded={showAll}
                  aria-label={`${showAll ? 'Less' : 'More'} releases in ${
                    group.key
                  }`}
                  onClick={() =>
                    setExpandedChangelogGroups((current) => ({
                      ...current,
                      [group.key]: !showAll,
                    }))
                  }
                >
                  {showAll
                    ? 'Less releases'
                    : `More releases (${group.releases.length - 5})`}
                </button>
              )}
            </div>
          );
        })
      ) : (
        <p>No Stable changelog is available.</p>
      )}
    </section>
  );
}

export default ComponentChangelog;
