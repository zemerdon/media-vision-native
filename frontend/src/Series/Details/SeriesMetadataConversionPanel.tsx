import React, { useCallback, useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import fetchJson, { urlBase } from 'Utilities/Fetch/fetchJson';
import styles from './SeriesMetadataConversionPanel.css';

interface OwnershipPreview {
  seriesId: number;
  title: string;
  currentSource: number | string;
  targetSource: number | string;
  imdbId: string | null;
  tvdbId: number;
  existingEpisodes: number;
  matchedEpisodes: number;
  episodesWithFiles: number;
  blockers: string[];
  canConvert: boolean;
  verificationToken: string;
}

interface SeriesMetadataConversionPanelProps {
  seriesId: number;
  currentSource: string;
  onClose: () => void;
  onConverted: () => void;
}

const route = `${urlBase}/api/v3/series/metadata-conversion`;
const headers = { 'X-Api-Key': window.MediaVision.apiKey };

function SeriesMetadataConversionPanel({
  seriesId,
  currentSource,
  onClose,
  onConverted,
}: SeriesMetadataConversionPanelProps) {
  const [target, setTarget] = useState(
    currentSource.toLowerCase() === 'imdb' || currentSource === '1' ? 0 : 1
  );
  const [preview, setPreview] = useState<OwnershipPreview | null>(null);
  const [isPreviewing, setIsPreviewing] = useState(true);
  const [isApplying, setIsApplying] = useState(false);
  const [error, setError] = useState('');
  const requestRef = useRef(0);

  // Choosing a source (including the initial target when opened) automatically
  // performs the read-only identity scan. Never reuse a previous source's proof.
  useEffect(() => {
    const requestId = ++requestRef.current;
    setIsPreviewing(true);
    setError('');
    setPreview(null);

    const runPreview = async () => {
      try {
        const response = await fetchJson<OwnershipPreview, void>({
          path: `${route}/preview?seriesId=${seriesId}&targetSource=${target}`,
          headers,
        });

        if (requestId === requestRef.current) {
          setPreview(response);
        }
      } catch {
        if (requestId === requestRef.current) {
          setError(
            'Could not verify the target metadata provider. Reopen this panel to retry.'
          );
        }
      } finally {
        if (requestId === requestRef.current) {
          setIsPreviewing(false);
        }
      }
    };

    runPreview();

    // Ignore late results on source change, Series navigation or unmount.
    return () => {
      requestRef.current += 1;
    };
  }, [seriesId, target]);

  const applyConversion = useCallback(async () => {
    if (
      !preview ||
      !preview.canConvert ||
      !preview.verificationToken ||
      preview.seriesId !== seriesId ||
      isPreviewing ||
      isApplying
    ) {
      return;
    }

    setIsApplying(true);
    setError('');

    try {
      await fetchJson<unknown, unknown>({
        path: `${route}/apply`,
        method: 'POST',
        headers,
        body: {
          seriesId,
          targetSource: target,
          expectedImdbId: preview.imdbId,
          expectedTvdbId: preview.tvdbId,
          expectedVerificationToken: preview.verificationToken,
          confirm: true,
        },
      });
      onConverted();
      onClose();
    } catch {
      setError(
        'Metadata conversion was not applied. Repeat the preview and check the provider.'
      );
    } finally {
      setIsApplying(false);
    }
  }, [
    seriesId,
    target,
    preview,
    isPreviewing,
    isApplying,
    onConverted,
    onClose,
  ]);

  const handleTargetChange = useCallback(
    (event: React.ChangeEvent<HTMLSelectElement>) => {
      // Clear the old proof immediately, before the new effect starts.
      requestRef.current += 1;
      setPreview(null);
      setError('');
      setIsPreviewing(true);
      setTarget(Number(event.target.value));
    },
    []
  );

  return (
    <div className={styles.panel}>
      <div className={styles.header}>
        <h2>Change metadata source</h2>
        <button type="button" disabled={isApplying} onClick={onClose}>
          Close
        </button>
      </div>
      <p>
        This is an explicit change for this Series only. Switching the default
        provider does not change ownership. Selecting a source automatically
        rescans and previews its identity. Nothing changes until you select
        Apply Verified Conversion.
      </p>
      <label className={styles.field}>
        <span>Target source</span>
        <select
          value={target}
          disabled={isApplying}
          onChange={handleTargetChange}
        >
          <option value={1}>IMDb</option>
          <option value={0}>TheTVDB</option>
        </select>
      </label>
      {isPreviewing ? (
        <p role="status" aria-live="polite">
          Rescanning and verifying {target === 0 ? 'TheTVDB' : 'IMDb'}…
        </p>
      ) : null}
      {error ? <p className={styles.warning}>{error}</p> : null}
      {preview && !isPreviewing ? (
        <div className={styles.result}>
          <p>
            Local Series #{preview.seriesId}: {preview.title}. IMDb:{' '}
            {preview.imdbId || 'unmapped'}; TVDB: {preview.tvdbId || 'unmapped'}
            .
          </p>
          <p>
            Episodes matched: {preview.matchedEpisodes} /{' '}
            {preview.existingEpisodes}. Existing files:{' '}
            {preview.episodesWithFiles}.
          </p>
          {preview.blockers.map((reason) => (
            <p key={reason} className={styles.warning}>
              {reason}
              {reason.includes('Enable the target provider') ? (
                <>
                  {' '}
                  Enable {target === 0 ? 'TheTVDB' : 'IMDb'} under{' '}
                  <Link to="/series/settings/metadatasource">
                    Series → Metadata Source
                  </Link>{' '}
                  before retrying.
                </>
              ) : null}
            </p>
          ))}
          {preview.canConvert && Boolean(preview.verificationToken) ? (
            <button
              type="button"
              disabled={isApplying || isPreviewing}
              onClick={applyConversion}
            >
              Apply Verified Conversion
            </button>
          ) : (
            <p>
              Conversion blocked. Existing episodes, files and identity remain
              unchanged.
            </p>
          )}
        </div>
      ) : null}
    </div>
  );
}

export default SeriesMetadataConversionPanel;
