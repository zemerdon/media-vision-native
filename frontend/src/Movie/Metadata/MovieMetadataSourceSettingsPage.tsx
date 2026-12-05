import { useQueryClient } from '@tanstack/react-query';
import React, { useCallback, useEffect, useState } from 'react';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import styles from 'Settings/MetadataSource/MetadataSourceSettings.css';
import SettingsToolbar from 'Settings/SettingsToolbar';
import fetchJson, { ApiError, urlBase } from 'Utilities/Fetch/fetchJson';
import translate from 'Utilities/String/translate';
import normalizeMoviePrimarySource from './normalizeMoviePrimarySource';

import 'Components/NeonAction.css';

interface MovieMetadataPreferences {
  primarySource: number | string;
  imdbEnabled: boolean;
  tmdbEnabled: boolean;
  wikidataEnabled: boolean;
  fallbackEnabled: boolean;
  artworkSource: 'tmdb' | 'mvartwork' | 'disabled';
  imdbApiBaseUrl: string | null;
  hasCustomApiKey: boolean;
  newImdbApiKey?: string;
  clearImdbApiKey?: boolean;
}

interface ConnectionResult {
  isConfigured: boolean;
  isReachable: boolean;
  message: string;
}

const apiPath = `${urlBase}/api/v3/movie/metadata-preferences`;
const apiHeaders = { 'X-Api-Key': window.MediaVision.apiKey };

function getValidationMessage(settings: MovieMetadataPreferences): string {
  const primarySource = normalizeMoviePrimarySource(settings.primarySource);

  if (!Number.isFinite(primarySource)) {
    return 'Choose a supported primary Movie metadata provider.';
  }

  if (!settings.imdbEnabled && !settings.tmdbEnabled) {
    return 'Enable at least one Movie metadata provider before saving.';
  }

  if (
    (primarySource === 0 && !settings.imdbEnabled) ||
    (primarySource === 1 && !settings.tmdbEnabled)
  ) {
    return 'Enable the selected primary provider before saving.';
  }

  if (!['tmdb', 'mvartwork', 'disabled'].includes(settings.artworkSource)) {
    return 'Choose a supported Movie artwork source.';
  }

  const endpoint = settings.imdbApiBaseUrl?.trim();

  if (endpoint) {
    try {
      const parsed = new URL(endpoint);

      if (
        (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') ||
        parsed.username ||
        parsed.password ||
        parsed.search ||
        parsed.hash
      ) {
        return 'Custom IMDb endpoint must be an HTTP(S) base URL without credentials or query parameters.';
      }
    } catch {
      return 'Enter a valid HTTP(S) URL for the custom IMDb endpoint.';
    }
  }

  return '';
}

function MovieMetadataSourceSettingsPage() {
  const [settings, setSettings] = useState<MovieMetadataPreferences | null>(
    null
  );
  const [apiKey, setApiKey] = useState('');
  const [clearKey, setClearKey] = useState(false);
  const [isWorking, setIsWorking] = useState(false);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const queryClient = useQueryClient();

  useEffect(() => {
    let mounted = true;
    fetchJson<MovieMetadataPreferences, void>({
      path: apiPath,
      headers: apiHeaders,
    })
      .then((data) => {
        if (mounted) {
          setSettings(data);
        }
      })
      .catch(() => {
        if (mounted) {
          setError('Unable to load Movie metadata settings.');
        }
      });

    return () => {
      mounted = false;
    };
  }, []);

  const save = useCallback(async () => {
    if (!settings || isWorking) {
      return;
    }

    const validationMessage = getValidationMessage(settings);

    if (validationMessage) {
      setError(validationMessage);
      setMessage('');
      return;
    }

    setIsWorking(true);
    setError('');
    setMessage('');

    try {
      const saved = await fetchJson<
        MovieMetadataPreferences,
        MovieMetadataPreferences
      >({
        path: apiPath,
        method: 'PUT',
        headers: apiHeaders,
        body: {
          ...settings,
          primarySource: normalizeMoviePrimarySource(settings.primarySource),
          newImdbApiKey: apiKey || undefined,
          clearImdbApiKey: clearKey,
        },
      });
      setSettings(saved);
      setApiKey('');
      setClearKey(false);

      // Switching Movie provider, endpoint or credentials must invalidate
      // only Movie title candidates, never Series query/cache state.
      queryClient.removeQueries({
        predicate: (query) =>
          JSON.stringify(query.queryKey).includes('/movie/lookup/title'),
      });

      setMessage(
        'Movie settings saved. Existing Movie title ownership is unchanged.'
      );
    } catch (saveError) {
      const genericError = 'Could not save Movie metadata preferences.';
      const apiError = saveError instanceof ApiError ? saveError : null;
      const serverMessage = apiError?.statusBody?.message;

      setError(
        apiError
          ? [genericError, `HTTP ${apiError.statusCode}.`, serverMessage]
              .filter(Boolean)
              .join(' ')
          : `${genericError} Check your connection and retry.`
      );
    } finally {
      setIsWorking(false);
    }
  }, [settings, apiKey, clearKey, isWorking, queryClient]);

  const testConnection = useCallback(async () => {
    setIsWorking(true);
    setError('');
    setMessage('');

    try {
      const result = await fetchJson<ConnectionResult, void>({
        path: `${apiPath}/test-connection`,
        headers: apiHeaders,
      });
      setMessage(result.message);
    } catch {
      setError('Unable to test the saved Movie IMDb connection.');
    } finally {
      setIsWorking(false);
    }
  }, []);

  const testWikidata = useCallback(async () => {
    setIsWorking(true);
    setError('');
    setMessage('');

    try {
      const result = await fetchJson<ConnectionResult, void>({
        path: apiPath + '/test-wikidata',
        headers: apiHeaders,
      });
      setMessage(result.message);
    } catch {
      setError('Unable to test the saved Wikidata connection.');
    } finally {
      setIsWorking(false);
    }
  }, []);

  const handlePrimaryChange = useCallback(
    (event: React.ChangeEvent<HTMLSelectElement>) =>
      setSettings((current) =>
        current
          ? { ...current, primarySource: Number(event.target.value) }
          : current
      ),
    []
  );
  const handleImdbEnabledChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) =>
      setSettings((current) =>
        current ? { ...current, imdbEnabled: event.target.checked } : current
      ),
    []
  );
  const handleTmdbEnabledChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) =>
      setSettings((current) =>
        current ? { ...current, tmdbEnabled: event.target.checked } : current
      ),
    []
  );
  const handleArtworkSourceChange = useCallback(
    (event: React.ChangeEvent<HTMLSelectElement>) =>
      setSettings((current) =>
        current
          ? {
              ...current,
              artworkSource: event.target.value as
                | 'tmdb'
                | 'mvartwork'
                | 'disabled',
            }
          : current
      ),
    []
  );

  const handleFallbackChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) =>
      setSettings((current) =>
        current
          ? { ...current, fallbackEnabled: event.target.checked }
          : current
      ),
    []
  );
  const handleApiUrlChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) =>
      setSettings((current) =>
        current ? { ...current, imdbApiBaseUrl: event.target.value } : current
      ),
    []
  );
  const handleApiKeyChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) =>
      setApiKey(event.target.value),
    []
  );
  const handleClearKeyChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => {
      const shouldClear = event.target.checked;
      setClearKey(shouldClear);

      if (shouldClear) {
        setApiKey('');
      }
    },
    []
  );

  const validationMessage = settings ? getValidationMessage(settings) : '';

  return (
    <PageContent title={translate('MetadataSourceSettings')}>
      <SettingsToolbar showSave={false} />
      <PageContentBody>
        <div className={styles.panel}>
          <h2 className={styles.heading}>Movie metadata providers</h2>
          <p className={styles.explanation}>
            Choose the provider for new Movie searches. Changing settings or
            using a fallback never changes existing Movie ownership, monitoring
            or files.
          </p>
          {error ? <div className={styles.error}>{error}</div> : null}
          {message ? <div className={styles.notice}>{message}</div> : null}
          {validationMessage ? (
            <div className={styles.error} role="alert">
              {validationMessage}
            </div>
          ) : null}
          {!settings ? (
            <p>Loading Movie metadata settings...</p>
          ) : (
            <div className={styles.fields}>
              <label className={styles.field}>
                <span>Primary provider</span>
                <select
                  value={normalizeMoviePrimarySource(settings.primarySource)}
                  onChange={handlePrimaryChange}
                >
                  <option value={0}>IMDb</option>
                  <option value={1}>TMDB</option>
                </select>
              </label>
              <label className={styles.checkbox}>
                <input
                  type="checkbox"
                  checked={settings.imdbEnabled}
                  onChange={handleImdbEnabledChange}
                />
                Enable IMDb
              </label>
              <label className={styles.checkbox}>
                <input
                  type="checkbox"
                  checked={settings.tmdbEnabled}
                  onChange={handleTmdbEnabledChange}
                />
                Enable TMDB
              </label>
              <label className={styles.checkbox}>
                <input
                  type="checkbox"
                  checked={settings.wikidataEnabled ?? false}
                  onChange={(event) =>
                    setSettings((current) =>
                      current
                        ? { ...current, wikidataEnabled: event.target.checked }
                        : current
                    )
                  }
                />
                Enable Wikidata (automatic recovery)
              </label>
              <div className={styles.note}>
                Automatically discover IDs and official-title search leads for
                unresolved Movie imports using enabled metadata providers. No API key or
                local database. Wikidata receives the searched title; only
                corroborated provider evidence can produce a blue suggestion.
                Conflicting identities remain for review.
              </div>
              <label className={styles.field}>
                <span>Artwork source for Movies</span>
                <select
                  value={settings.artworkSource ?? 'tmdb'}
                  onChange={handleArtworkSourceChange}
                >
                  <option value="tmdb">TMDB (default)</option>
                  <option value="mvartwork">
                    MVArtwork (Media Vision API)
                  </option>
                  <option value="disabled">Disabled</option>
                </select>
              </label>
              <div className={styles.note}>
                Movie artwork uses Movie-specific metadata settings and
                credentials only. Optional MVArtwork is managed by the
                independent MV API. Missing cache images retain the existing
                trusted remote-poster fallback; media files are never changed.
              </div>
              <label className={styles.checkbox}>
                <input
                  type="checkbox"
                  checked={settings.fallbackEnabled}
                  onChange={handleFallbackChange}
                />
                Use another enabled provider when the primary is unavailable or
                returns no results
              </label>
              <div className={styles.note}>
                For a pure IMDb-versus-TMDB Diagnostics comparison, disable
                fallback during each capture. Movie records still require a
                linked IMDb identity even when TMDB supplies the match.
              </div>
              <label className={styles.field}>
                <span>Custom Movie IMDb API base URL (optional)</span>
                <input
                  type="url"
                  value={settings.imdbApiBaseUrl || ''}
                  placeholder="Use installed hosted metadata service"
                  onChange={handleApiUrlChange}
                />
              </label>
              <label className={styles.field}>
                <span>Custom Movie API key</span>
                <input
                  type="password"
                  autoComplete="new-password"
                  value={apiKey}
                  disabled={clearKey || isWorking}
                  placeholder={
                    settings.hasCustomApiKey
                      ? 'Configured - leave blank to keep it'
                      : 'Needed only for a custom IMDb API server'
                  }
                  onChange={handleApiKeyChange}
                />
              </label>
              <label className={styles.checkbox}>
                <input
                  type="checkbox"
                  checked={clearKey}
                  onChange={handleClearKeyChange}
                />
                Clear saved Movie API key
              </label>
              <div className={styles.actions}>
                <button
                  className="mv-neon-action"
                  type="button"
                  disabled={isWorking || Boolean(validationMessage)}
                  onClick={save}
                >
                  Save Movie settings
                </button>
                <button
                  className="mv-neon-action"
                  type="button"
                  disabled={isWorking}
                  onClick={testConnection}
                >
                  Test saved IMDb connection
                </button>
                <button
                  className="mv-neon-action"
                  type="button"
                  disabled={isWorking || !settings.wikidataEnabled}
                  onClick={testWikidata}
                >
                  Test saved Wikidata connection
                </button>
              </div>
              <div className={styles.note}>
                The custom URL and credential belong only to Movies. Series
                settings remain independent. Changing providers does not convert
                existing Movie metadata ownership.
              </div>
            </div>
          )}
        </div>
      </PageContentBody>
    </PageContent>
  );
}

export default MovieMetadataSourceSettingsPage;
