import { useQueryClient } from '@tanstack/react-query';
import React, { MouseEvent, useCallback, useState } from 'react';
import Icon from 'Components/Icon';
import { icons } from 'Helpers/Props';
import fetchJson from 'Utilities/Fetch/fetchJson';
import getQueryPath from 'Utilities/Fetch/getQueryPath';
import styles from './ProfileCopyButton.css';

type Source = 'series' | 'movie';
type Kind = 'quality' | 'release' | 'delay';

interface Props {
  id: number;
  source: Source;
  kind: Kind;
}

interface CopyPreview {
  source: Source;
  destination: Source;
  kind: Kind;
  sourceName?: string;
  newName?: string;
  canCopy: boolean;
  warnings: string[];
  blockingReasons: string[];
}

function ProfileCopyButton({ id, source, kind }: Props) {
  const destination = source === 'series' ? 'Movies' : 'Series';
  const [open, setOpen] = useState(false);
  const [preview, setPreview] = useState<CopyPreview | null>(null);
  const [name, setName] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const queryClient = useQueryClient();

  const loadPreview = useCallback(
    async (newName?: string) => {
      const params = new URLSearchParams({
        source,
        kind,
        id: String(id),
      });

      if (newName) {
        params.set('newName', newName);
      }

      return fetchJson<CopyPreview, void>({
        path: getQueryPath(`/profile-copy?${params.toString()}`, '/api/v3'),
        headers: { 'X-Api-Key': window.MediaVision.apiKey },
      });
    },
    [id, kind, source]
  );

  const handleOpen = useCallback(
    async (event: MouseEvent<HTMLButtonElement>) => {
      event.stopPropagation();
      setOpen(true);
      setPreview(null);
      setError('');
      setBusy(true);

      try {
        const result = await loadPreview();
        setPreview(result);
        setName(result.newName || '');
      } catch {
        setError('Unable to preview the cross-manager profile copy.');
      } finally {
        setBusy(false);
      }
    },
    [loadPreview]
  );

  const handleCancel = useCallback((event: MouseEvent<HTMLButtonElement>) => {
    event.stopPropagation();
    setOpen(false);
  }, []);

  const handleCopy = useCallback(
    async (event: MouseEvent<HTMLButtonElement>) => {
      event.stopPropagation();
      setBusy(true);
      setError('');

      try {
        const fresh = await loadPreview(name);
        setPreview(fresh);

        if (!fresh.canCopy) {
          setError('Resolve the destination profile conflicts before copying.');
          return;
        }

        await fetchJson<object, object>({
          method: 'POST',
          path: getQueryPath('/profile-copy', '/api/v3'),
          headers: { 'X-Api-Key': window.MediaVision.apiKey },
          body: { source, kind, id, newName: name, confirmed: true },
        });
        await queryClient.invalidateQueries();
        setOpen(false);
      } catch {
        setError(
          'Profile could not be copied safely. No destination record was confirmed.'
        );
      } finally {
        setBusy(false);
      }
    },
    [id, kind, loadPreview, name, queryClient, source]
  );

  const handleStopPropagation = useCallback(
    (event: MouseEvent<HTMLDivElement>) => event.stopPropagation(),
    []
  );
  const handleNameChange = useCallback(
    (event: React.ChangeEvent<HTMLInputElement>) => setName(event.target.value),
    []
  );

  return (
    <>
      <button
        type="button"
        className={styles.copyButton + " mv-profile-copy"}
        title={'Copy to ' + destination}
        aria-label={'Copy to ' + destination}
        onClick={handleOpen}
      >
        <Icon name={source === 'series' ? icons.EXPORT : icons.CLIPBOARD} size={16} />
      </button>
      {open ? (
        <div className={styles.overlay}>
          <div
            role="dialog"
            aria-modal="true"
            aria-label={`Copy profile to ${destination}`}
            className={styles.dialog}
            onClick={handleStopPropagation}
          >
            <h2>
              Copy {kind} profile to {destination}
            </h2>
            <p>
              A one-time copy, not synchronization. The destination manager will
              receive a new profile and independent identifiers.
            </p>
            {busy && !preview ? <p>Validating source profile…</p> : null}
            {preview ? (
              <>
                <p>
                  <strong>Source:</strong>{' '}
                  {preview.sourceName || `${kind} #${id}`}
                </p>
                {kind !== 'delay' ? (
                  <label className={styles.field}>
                    Destination profile name
                    <input
                      type="text"
                      maxLength={200}
                      value={name}
                      onChange={handleNameChange}
                    />
                  </label>
                ) : null}
                {preview.warnings.map((warning) => (
                  <p key={warning} className={styles.warning}>
                    {warning}
                  </p>
                ))}
                {preview.blockingReasons.map((reason) => (
                  <p key={reason} className={styles.error}>
                    {reason}
                  </p>
                ))}
                <p className={styles.warning}>
                  Existing profiles are preserved. A duplicate name cannot
                  overwrite an existing profile; choose another name instead.
                </p>
              </>
            ) : null}
            {error ? (
              <p role="alert" className={styles.error}>
                {error}
              </p>
            ) : null}
            <div className={styles.actions}>
              <button type="button" onClick={handleCancel}>
                Cancel
              </button>
              <button
                type="button"
                disabled={
                  !preview || busy || (kind !== 'delay' && !name.trim())
                }
                onClick={handleCopy}
              >
                {busy ? 'Checking…' : 'Review and copy'}
              </button>
            </div>
          </div>
        </div>
      ) : null}
    </>
  );
}

export default ProfileCopyButton;
