import React, { useCallback, useRef, useState } from 'react';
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
  const [isWorking, setIsWorking] = useState(false);
  const [error, setError] = useState('');
  const requestRef = useRef(0);

  const previewConversion = useCallback(async () => {
    const requestId = ++requestRef.current;
    setIsWorking(true);
    setError('');
    setPreview(null);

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
        setError('Could not verify the target metadata provider.');
      }
    } finally {
      if (requestId === requestRef.current) {
        setIsWorking(false);
      }
    }
  }, [seriesId, target]);

  const applyConversion = useCallback(async () => {
    if (!preview || !preview.canConvert) {
      return;
    }

    setIsWorking(true);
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
      setIsWorking(false);
    }
  }, [seriesId, target, preview, onConverted, onClose]);

  const handleTargetChange = useCallback(
    (event: React.ChangeEvent<HTMLSelectElement>) => {
      requestRef.current += 1;
      setTarget(Number(event.target.value));
      setPreview(null);
      setIsWorking(false);
    },
    []
  );

  return (
    <div className={styles.panel}>
      <div className={styles.header}>
        <h2>Rescan / change metadata source</h2>
        <button type="button" disabled={isWorking} onClick={onClose}>
          Close
        </button>
      </div>
      <p>
        This is an explicit change for this Series only. Switching the default
        provider does not change ownership. Conversion must verify IMDb/TVDB
        identity and every existing episode number first.
      </p>
      <label className={styles.field}>
        <span>Target source</span>
        <select
          value={target}
          disabled={isWorking}
          onChange={handleTargetChange}
        >
          <option value={1}>IMDb</option>
          <option value={0}>TheTVDB</option>
        </select>
      </label>
      <button type="button" disabled={isWorking} onClick={previewConversion}>
        Rescan and preview
      </button>
      {error ? <p className={styles.warning}>{error}</p> : null}
      {preview ? (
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
                  {' '}Enable {target === 0 ? 'TheTVDB' : 'IMDb'} under
                  {' '}<Link to="/series/settings/metadatasource">
                    Series → Metadata Source
                  </Link>
                  {' '}before retrying.
                </>
              ) : null}
            </p>
          ))}
          {preview.canConvert ? (
            <button
              type="button"
              disabled={isWorking}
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
