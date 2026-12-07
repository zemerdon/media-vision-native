import React, { useCallback, useEffect, useState } from 'react';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import SettingsToolbar from 'Settings/SettingsToolbar';
import fetchJson, { urlBase } from 'Utilities/Fetch/fetchJson';
import translate from 'Utilities/String/translate';
import styles from './MetadataSourceSettings.css';

import 'Components/NeonAction.css';

interface SeriesPreferences {
  primarySource: number | string;
  imdbEnabled: boolean;
  tvdbEnabled: boolean;
  tvMazeEnabled: boolean;
  imdbArtworkSource: 'tvdb' | 'mvartwork' | 'disabled';
  tmdbEnabled: boolean;
  fallbackEnabled: boolean;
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

const apiPath = `${urlBase}/api/v3/series/metadata-preferences`;
const apiHeaders = { 'X-Api-Key': window.MediaVision.apiKey };

function primaryNumber(source: number | string): number {
  if (typeof source === 'number') {
    return source;
  }

  return source.toLowerCase() === 'tvdb' ? 0 : 1;
}

function getValidationMessage(settings: SeriesPreferences): string {
  if (!settings.imdbEnabled && !settings.tvdbEnabled) {
    return 'Enable at least one Series metadata provider before saving.';
  }

  const primary = primaryNumber(settings.primarySource);

  if (
    (primary === 1 && !settings.imdbEnabled) ||
    (primary === 0 && !settings.tvdbEnabled)
  ) {
    return 'Enable the selected primary provider before saving.';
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

function MetadataSourceSettings() {
  const [settings, setSettings] = useState<SeriesPreferences | null>(null);
  const [apiKey, setApiKey] = useState('');
  const [clearKey, setClearKey] = useState(false);
  const [isWorking, setIsWorking] = useState(false);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');

  useEffect(() => {
    let mounted = true;

    fetchJson<SeriesPreferences, void>({ path: apiPath, headers: apiHeaders })
      .then((data) => {
        if (mounted) {
          setSettings(data);
        }
      })
      .catch(() => {
        if (mounted) {
          setError('Unable to load Series metadata settings.');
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
      const saved = await fetchJson<SeriesPreferences, SeriesPreferences>({
        path: apiPath,
        method: 'PUT',
        headers: apiHeaders,
        body: {
          ...settings,
          primarySource: primaryNumber(settings.primarySource),
          newImdbApiKey: apiKey || undefined,
          clearImdbApiKey: clearKey,
        },
      });
      setSettings(saved);
      setApiKey('');
      setClearKey(false);
      setMessage(
        'Series settings saved. Existing title ownership is unchanged.'
      );
    } catch {
      setError(
        'Could not save Series metadata preferences. Check the provider and URL.'
      );
    } finally {
      setIsWorking(false);
    }
  }, [settings, apiKey, clearKey, isWorking]);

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
      setError('Unable to test the saved Series IMDb connection.');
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
  const handleTvdbEnabledChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) =>
      setSettings((current) =>
        current ? { ...current, tvdbEnabled: event.target.checked } : current
      ),
    []
  );
  const handleTvMazeEnabledChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) =>
      setSettings((current) =>
        current ? { ...current, tvMazeEnabled: event.target.checked } : current
      ),
    []
  );
  const handleArtworkSourceChange = useCallback(
    (event: React.ChangeEvent<HTMLSelectElement>) =>
      setSettings((current) =>
        current
          ? {
              ...current,
              imdbArtworkSource: event.target.value as
                | 'tvdb'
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

  const primary = settings ? primaryNumber(settings.primarySource) : 1;
  const validationMessage = settings ? getValidationMessage(settings) : '';

  return (
    <PageContent title={translate('MetadataSourceSettings')}>
      <SettingsToolbar showSave={false} />
      <PageContentBody>
        <div className={styles.panel}>
          <h2 data-mv-heading="page" className={styles.heading}>
            Series metadata providers
          </h2>
          <p className={styles.explanation}>
            Choose the provider for new Series searches. Changing settings or
            using a fallback never changes existing Series ownership, episodes,
            monitoring or files.
          </p>
          {error ? <div className={styles.error}>{error}</div> : null}
          {message ? <div className={styles.notice}>{message}</div> : null}
          {validationMessage ? (
            <div className={styles.error} role="alert">
              {validationMessage}
            </div>
          ) : null}
          {!settings ? (
            <p>Loading Series metadata settings...</p>
          ) : (
            <div className={styles.fields}>
              <label className={styles.field}>
                <span>Primary provider</span>
                <select value={primary} onChange={handlePrimaryChange}>
                  <option value={1}>IMDb</option>
                  <option value={0}>TheTVDB</option>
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
                  checked={settings.tvdbEnabled}
                  onChange={handleTvdbEnabledChange}
                />
                Enable TheTVDB
              </label>
              <label className={styles.checkbox}>
                <input
                  type="checkbox"
                  checked={settings.tvMazeEnabled ?? true}
                  onChange={handleTvMazeEnabledChange}
                />
                Enable TVMaze
              </label>
              <div className={styles.note}>
                TVMaze can discover additional Series identities for unresolved
                imports. TVDb must corroborate the result. No IMDb database or
                API key is required. Suggested matches still require review.
              </div>
              <label className={styles.field}>
                <span>Artwork source for IMDb-owned Series</span>
                <select
                  value={settings.imdbArtworkSource ?? 'tvdb'}
                  onChange={handleArtworkSourceChange}
                >
                  <option value="tvdb">TheTVDB (default)</option>
                  <option value="mvartwork">
                    MVArtwork (Media Vision API)
                  </option>
                  <option value="disabled">Disabled</option>
                </select>
              </label>
              <div className={styles.note}>
                TheTVDB artwork is enabled by default, independently of the
                Series metadata provider. Only artwork from a verified IMDb
                identity is accepted; Series ownership, episode IDs, monitoring
                and files remain unchanged. MVArtwork is optional, requires the
                separate component installed through the MV API administrator,
                and falls back to existing trusted remote artwork while
                unavailable.
              </div>
              <label className={styles.checkbox}>
                <input
                  type="checkbox"
                  checked={settings.fallbackEnabled}
                  onChange={handleFallbackChange}
                />
                Use another enabled provider when the primary is unavailable
              </label>
              <div className={styles.note}>
                TMDb Series/episode metadata is not yet a complete supported
                provider.
              </div>
              <label className={styles.field}>
                <span>Custom Series IMDb API base URL (optional)</span>
                <input
                  type="url"
                  value={settings.imdbApiBaseUrl || ''}
                  placeholder="Use installed hosted metadata service"
                  onChange={handleApiUrlChange}
                />
              </label>
              <label className={styles.field}>
                <span>Custom Series API key</span>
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
                Clear saved Series API key
              </label>
              <div className={styles.actions}>
                <button
                  className="mv-neon-action"
                  type="button"
                  disabled={isWorking || Boolean(validationMessage)}
                  onClick={save}
                >
                  Save Series settings
                </button>
                <button
                  className="mv-neon-action"
                  type="button"
                  disabled={isWorking}
                  onClick={testConnection}
                >
                  Test saved IMDb connection
                </button>
              </div>
              <div className={styles.note}>
                The custom URL and credential belong only to Series. Movies
                remains independent. To change an existing title from TVDB to
                IMDb or back, use the separate verified rescan/convert action
                rather than changing these settings.
              </div>
            </div>
          )}
        </div>
      </PageContentBody>
    </PageContent>
  );
}

export default MetadataSourceSettings;
