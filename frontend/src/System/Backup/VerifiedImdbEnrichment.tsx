import React, { useCallback, useState } from 'react';
import Alert from 'Components/Alert';
import 'Components/NeonAction.css';
import { kinds } from 'Helpers/Props';
import fetchJson, { urlBase } from 'Utilities/Fetch/fetchJson';

interface Candidate {
  seriesId?: number;
  movieId?: number;
  tvdbId?: number;
  tmdbId?: number;
  imdbId: string;
  title: string;
  year: number;
  token: string;
}
interface Preview {
  eligible: number;
  unresolved: number;
  candidates: Candidate[];
}
interface ApplyResult {
  linked: number;
  rejected: number;
}
interface Props {
  manager: 'Series' | 'Movies';
  onSaved: () => void;
}

// Never match by title alone: only validated primary provider cross-references.
function VerifiedImdbEnrichment({ manager, onSaved }: Props) {
  const [preview, setPreview] = useState<Preview | null>(null);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState('');
  const [error, setError] = useState(false);
  const api =
    manager === 'Series'
      ? '/series/imdb-auto-enrichment'
      : '/movie/imdb-auto-enrichment';
  const path = `${urlBase}/api/v3${api}`;

  const findVerified = useCallback(async () => {
    if (busy) return;
    setBusy(true);
    setPreview(null);
    setError(false);
    setMessage('Checking primary-ID cross-references against IMDb…');

    try {
      const found = await fetchJson<Preview, void>({
        path: `${path}/preview`,
        headers: { 'X-Api-Key': window.MediaVision.apiKey },
      });
      setPreview(found);
      setMessage(
        `Verified ${found.candidates.length} of ${
          found.eligible
        } unlinked ${manager.toLowerCase()}; ${
          found.unresolved
        } remain unresolved.`
      );
    } catch {
      setMessage(
        'Provider evidence could not be verified. No IMDb IDs have been changed.'
      );
      setError(true);
    } finally {
      setBusy(false);
    }
  }, [busy, path, manager]);

  const applyVerified = useCallback(async () => {
    if (
      busy ||
      !preview?.candidates.length ||
      !window.confirm(
        `Link ${preview.candidates.length} independently verified secondary IMDb IDs to ${manager}? ` +
          `Only empty IMDb fields may be updated. Primary provider IDs, files and settings stay unchanged.`
      )
    ) {
      return;
    }

    setBusy(true);
    setError(false);

    try {
      const result = await fetchJson<
        ApplyResult,
        {
          confirm: boolean;
          candidates: Candidate[];
        }
      >({
        path: `${path}/apply`,
        method: 'POST',
        headers: { 'X-Api-Key': window.MediaVision.apiKey },
        body: { confirm: true, candidates: preview.candidates },
      });
      setMessage(
        `Linked ${result.linked} verified IMDb IDs. ${result.rejected} were withheld because evidence or existing data changed.`
      );
      setPreview(null);
      onSaved();
    } catch {
      setMessage(
        'Could not apply the verified matches. No retry was attempted; recheck provider evidence.'
      );
      setPreview(null);
      setError(true);
    } finally {
      setBusy(false);
    }
  }, [busy, preview, manager, path, onSaved]);

  return (
    <section className="mv-verified-imdb-enrichment" aria-label={`${manager} verified IMDb ID enrichment`}>
      <p>
        <strong>Find missing IMDb IDs:</strong> check trusted{' '}
        {manager === 'Series' ? 'TVDb' : 'TMDb'} IDs against IMDb. Missing or
        conflicting cross-references remain for review. Preview results before
        applying any links.
      </p>
      <div className="mv-verified-imdb-actions">
        <button className="mv-neon-action" type="button" disabled={busy} onClick={findVerified}>
          {busy ? 'Checking…' : 'Find missing IMDb IDs'}
        </button>
        {preview?.candidates.length ? (
          <button className="mv-neon-action" type="button" disabled={busy} onClick={applyVerified}>
            Apply {preview.candidates.length} verified links
          </button>
        ) : null}
      </div>
      {message ? (
        <Alert kind={error ? kinds.WARNING : kinds.INFO}>{message}</Alert>
      ) : null}
      {preview?.candidates.length ? (
        <details>
          <summary>Show independently verified matches</summary>
          <ul>
            {preview.candidates.map((c) => (
              <li key={`${String(c.seriesId ?? c.movieId)}-${c.imdbId}`}>
                {c.title} ({c.year}): {manager === 'Series' ? 'TVDb' : 'TMDb'}{' '}
                {c.tvdbId ?? c.tmdbId} → IMDb {c.imdbId}
              </li>
            ))}
          </ul>
        </details>
      ) : null}
    </section>
  );
}

export default VerifiedImdbEnrichment;
