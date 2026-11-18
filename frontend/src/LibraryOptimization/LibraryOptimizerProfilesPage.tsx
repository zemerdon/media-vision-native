import { useMutation, useQueryClient } from '@tanstack/react-query';
import React, { ChangeEvent, useCallback, useMemo, useState } from 'react';
import Alert from 'Components/Alert';
import FieldSet from 'Components/FieldSet';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import SettingsToolbar from 'Settings/SettingsToolbar';
import fetchJson from 'Utilities/Fetch/fetchJson';
import getQueryPath from 'Utilities/Fetch/getQueryPath';
import translate from 'Utilities/String/translate';
import styles from './LibraryOptimizerProfilesPage.css';

type Manager = 'series' | 'movies';

interface OptimizerProfile {
  id: number;
  name: string;
  preset: number;
  enabled: boolean;
  mode: number;
  targetResolution: number;
  minimumSavingsPercent: number;
  preserveHdr: boolean;
  requireEnglishAudio: boolean;
  targetCodec: string;
  requireValidatedPictureQuality: boolean;
  requireHumanApprovalForReplacement: boolean;
  allowAutomatedDownloads: boolean;
  preferredAudio: number;
  uncertainResults: number;
}

interface Props {
  manager: Manager;
}

const presetOptions = [
  { value: 0, label: 'Preserve Quality' },
  { value: 1, label: 'Balanced' },
  { value: 2, label: 'Maximum Savings' },
  { value: 3, label: 'Custom' },
];

const resolutionOptions = [
  { value: 0, label: 'Preserve original resolution or upgrade' },
  { value: 480, label: '480p' },
  { value: 720, label: '720p' },
  { value: 1080, label: '1080p' },
  { value: 2160, label: '2160p' },
];

function newProfile(): OptimizerProfile {
  return {
    id: 0,
    name: 'Preserve Quality',
    preset: 0,
    enabled: false,
    mode: 0,
    targetResolution: 0,
    minimumSavingsPercent: 10,
    preserveHdr: true,
    requireEnglishAudio: true,
    targetCodec: 'hevc',
    requireValidatedPictureQuality: true,
    requireHumanApprovalForReplacement: true,
    allowAutomatedDownloads: false,
    preferredAudio: 0,
    uncertainResults: 1,
  };
}

interface ProfileRowProps {
  profile: OptimizerProfile;
  disabled: boolean;
  onEdit: (profile: OptimizerProfile) => void;
  onDelete: (id: number) => void;
}

function ProfileRow({ profile, disabled, onEdit, onDelete }: ProfileRowProps) {
  const handleEdit = useCallback(() => onEdit(profile), [onEdit, profile]);
  const handleDelete = useCallback(
    () => onDelete(profile.id),
    [onDelete, profile.id]
  );

  return (
    <div className={styles.profileSummary}>
      <div>
        <strong>{profile.name}</strong>
        <div className={styles.meta}>
          {presetOptions.find((item) => item.value === profile.preset)?.label ??
            'Custom'}
          {' · '}
          {profile.enabled ? 'Configured (no jobs running)' : 'Disabled'}
        </div>
      </div>
      <div className={styles.actions}>
        <button type="button" disabled={disabled} onClick={handleEdit}>
          Edit
        </button>
        <button type="button" disabled={disabled} onClick={handleDelete}>
          Delete
        </button>
      </div>
    </div>
  );
}

function LibraryOptimizerProfilesPage({ manager }: Props) {
  // The URL is determined by the manager route, never by a saved profile.
  const path =
    manager === 'series'
      ? '/series/libraryoptimizerprofile'
      : '/movie/libraryoptimizerprofile';
  const apiRoot = '/api/v3';
  const queryKey = useMemo(() => [apiRoot, path], [path]);
  const queryOptions = useMemo(() => ({ apiRoot, path }), [path]);
  const { data, isFetching, error } =
    useApiQuery<OptimizerProfile[]>(queryOptions);
  const queryClient = useQueryClient();
  const [draft, setDraft] = useState<OptimizerProfile | null>(null);
  const [deleteId, setDeleteId] = useState<number | null>(null);
  const [localError, setLocalError] = useState<string | null>(null);
  const profiles = data ?? [];

  const mutation = useMutation<unknown, Error, { profile: OptimizerProfile }>({
    mutationFn: ({ profile }) => {
      // No download dispatcher or replacement authorisation exists yet.
      const safeProfile = {
        ...profile,
        allowAutomatedDownloads: false,
        requireValidatedPictureQuality: true,
        requireHumanApprovalForReplacement: true,
      };
      return fetchJson<unknown, OptimizerProfile>({
        path: getQueryPath(
          profile.id ? `${path}/${profile.id}` : path,
          apiRoot
        ),
        method: profile.id ? 'PUT' : 'POST',
        headers: {
          'X-Api-Key': window.MediaVision.apiKey,
          'X-MediaVision-Client': 'MediaVision',
        },
        body: safeProfile,
      });
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey });
      setDraft(null);
      setLocalError(null);
    },
    onError: () =>
      setLocalError(
        'Could not save this profile. Please review the settings and try again.'
      ),
  });

  const deletion = useMutation<unknown, Error, number>({
    mutationFn: (id) =>
      fetchJson<unknown, void>({
        path: getQueryPath(`${path}/${id}`, apiRoot),
        method: 'DELETE',
        headers: {
          'X-Api-Key': window.MediaVision.apiKey,
          'X-MediaVision-Client': 'MediaVision',
        },
      }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey });
      setDeleteId(null);
      setLocalError(null);
    },
    onError: () => {
      setDeleteId(null);
      setLocalError('Unable to delete this profile.');
    },
  });

  const handleFieldChange = useCallback(
    (event: ChangeEvent<HTMLInputElement | HTMLSelectElement>) => {
      const { name, value, type } = event.currentTarget;
      const checked = (event.currentTarget as HTMLInputElement).checked;

      setDraft((previous) => {
        if (!previous) {
          return previous;
        }

        if (name === 'preset') {
          const preset = Number(value);
          const defaults: Partial<OptimizerProfile>[] = [
            {
              name: 'Preserve Quality',
              targetResolution: 0,
              minimumSavingsPercent: 10,
            },
            {
              name: 'Balanced',
              targetResolution: 1080,
              minimumSavingsPercent: 20,
            },
            {
              name: 'Maximum Savings',
              targetResolution: 720,
              minimumSavingsPercent: 35,
            },
            {},
          ];

          return { ...previous, preset, ...defaults[preset] };
        }

        if (name === 'name' || name === 'targetCodec') {
          return { ...previous, [name]: value };
        }

        if (
          name === 'enabled' ||
          name === 'preserveHdr' ||
          name === 'requireEnglishAudio'
        ) {
          return { ...previous, [name]: type === 'checkbox' && checked };
        }

        if (
          name === 'mode' ||
          name === 'targetResolution' ||
          name === 'minimumSavingsPercent' ||
          name === 'preferredAudio' ||
          name === 'uncertainResults'
        ) {
          return { ...previous, [name]: Number(value) };
        }

        return previous;
      });
    },
    []
  );

  const handleAdd = useCallback(() => {
    setLocalError(null);
    setDraft(newProfile());
  }, []);

  const handleEdit = useCallback((profile: OptimizerProfile) => {
    setLocalError(null);
    setDraft({ ...profile });
  }, []);

  const handleDeleteRequest = useCallback((id: number) => {
    setDeleteId(id);
  }, []);

  const handleCancel = useCallback(() => setDraft(null), []);

  const handleSave = useCallback(() => {
    if (draft) {
      mutation.mutate({ profile: draft });
    }
  }, [draft, mutation]);

  const handleConfirmDelete = useCallback(() => {
    if (deleteId != null) {
      deletion.mutate(deleteId);
    }
  }, [deleteId, deletion]);

  const handleCancelDelete = useCallback(() => setDeleteId(null), []);

  const isBusy = mutation.isPending || deletion.isPending;
  const isDirty =
    draft != null &&
    JSON.stringify(draft) !==
      JSON.stringify(
        profiles.find((profile) => profile.id === draft.id) ?? null
      );

  return (
    <PageContent title={translate('LibraryOptimizer')}>
      <SettingsToolbar showSave={false} hasPendingChanges={isDirty} />
      <PageContentBody>
        <FieldSet legend={translate('LibraryOptimizer')}>
          <Alert kind="warning">
            {translate('LibraryOptimizerSafetyNotice')}
          </Alert>

          <p>
            {manager === 'series' ? 'Series' : 'Movies'} profiles are stored
            independently. These settings do not initiate searches, downloads,
            file replacement, or media library changes.
          </p>

          {isFetching && !data ? <p>Loading profiles…</p> : null}
          {error ? (
            <Alert kind="danger">
              {translate('LibraryOptimizerLoadError')}
            </Alert>
          ) : null}
          {localError ? <Alert kind="danger">{localError}</Alert> : null}

          {!error && profiles.length === 0 && !isFetching ? (
            <p>{translate('LibraryOptimizerNoProfiles')}</p>
          ) : null}

          <div className={styles.profileList}>
            {profiles.map((profile) => (
              <ProfileRow
                key={profile.id}
                profile={profile}
                disabled={isBusy || draft != null}
                onEdit={handleEdit}
                onDelete={handleDeleteRequest}
              />
            ))}
          </div>

          {draft === null ? (
            <button
              type="button"
              disabled={isBusy || !!error}
              onClick={handleAdd}
            >
              {translate('LibraryOptimizerAddProfile')}
            </button>
          ) : (
            <section className={styles.editor}>
              <h3>
                {draft.id ? 'Edit optimizer profile' : 'New optimizer profile'}
              </h3>
              <div className={styles.fields}>
                <label>
                  Profile name
                  <input
                    name="name"
                    type="text"
                    value={draft.name}
                    maxLength={150}
                    onChange={handleFieldChange}
                  />
                </label>

                <label>
                  Preset
                  <select
                    name="preset"
                    value={draft.preset}
                    onChange={handleFieldChange}
                  >
                    {presetOptions.map((option) => (
                      <option key={option.value} value={option.value}>
                        {option.label}
                      </option>
                    ))}
                  </select>
                </label>

                <label>
                  Operating mode
                  <select
                    name="mode"
                    value={draft.mode}
                    onChange={handleFieldChange}
                  >
                    <option value={0}>Audit Only</option>
                    <option value={1}>
                      Isolated Validation (pipeline not yet available)
                    </option>
                    {draft.mode === 2 ? (
                      <option value={2}>
                        Replacement approval (not currently available)
                      </option>
                    ) : null}
                  </select>
                </label>

                <label>
                  Target resolution
                  <select
                    name="targetResolution"
                    value={draft.targetResolution}
                    onChange={handleFieldChange}
                  >
                    {resolutionOptions.map((option) => (
                      <option key={option.value} value={option.value}>
                        {option.label}
                      </option>
                    ))}
                  </select>
                </label>

                <label>
                  Minimum space savings (%)
                  <input
                    type="number"
                    name="minimumSavingsPercent"
                    min={0}
                    max={95}
                    value={draft.minimumSavingsPercent}
                    onChange={handleFieldChange}
                  />
                </label>

                <label>
                  Preferred video codec
                  <select
                    name="targetCodec"
                    value={draft.targetCodec}
                    onChange={handleFieldChange}
                  >
                    <option value="hevc">HEVC (H.265)</option>
                    <option value="av1">AV1</option>
                    <option value="h264">H.264</option>
                  </select>
                </label>

                <label>
                  English audio channel preference
                  <select
                    name="preferredAudio"
                    value={draft.preferredAudio}
                    onChange={handleFieldChange}
                  >
                    <option value={0}>Stereo, then 5.1, then 7.1</option>
                    <option value={1}>5.1, then 7.1, then stereo</option>
                    <option value={2}>Preserve original channels</option>
                  </select>
                </label>

                <label>
                  Unverifiable candidates
                  <select
                    name="uncertainResults"
                    value={draft.uncertainResults}
                    onChange={handleFieldChange}
                  >
                    <option value={1}>Skip automatically</option>
                    <option value={0}>
                      Queue for UI review (not yet available)
                    </option>
                  </select>
                </label>
              </div>

              <div className={styles.checks}>
                <label>
                  <input
                    name="enabled"
                    type="checkbox"
                    checked={draft.enabled}
                    onChange={handleFieldChange}
                  />
                  Mark profile enabled (configuration only)
                </label>
                <label>
                  <input
                    name="preserveHdr"
                    type="checkbox"
                    checked={draft.preserveHdr}
                    onChange={handleFieldChange}
                  />
                  Preserve HDR
                </label>
                <label>
                  <input
                    name="requireEnglishAudio"
                    type="checkbox"
                    checked={draft.requireEnglishAudio}
                    onChange={handleFieldChange}
                  />
                  Require English audio
                </label>
              </div>

              <div className={styles.actions}>
                <button
                  type="button"
                  disabled={
                    isBusy ||
                    !draft.name.trim() ||
                    draft.minimumSavingsPercent < 0 ||
                    draft.minimumSavingsPercent > 95 ||
                    !isDirty
                  }
                  onClick={handleSave}
                >
                  {mutation.isPending ? 'Saving…' : 'Save profile'}
                </button>
                <button type="button" disabled={isBusy} onClick={handleCancel}>
                  Cancel
                </button>
              </div>
            </section>
          )}
        </FieldSet>
      </PageContentBody>

      <ConfirmModal
        isOpen={deleteId != null}
        title="Delete optimizer profile?"
        message="Delete only this manager's optimizer profile? No media files will be changed."
        kind="danger"
        confirmLabel="Delete profile"
        isSpinning={deletion.isPending}
        onConfirm={handleConfirmDelete}
        onCancel={handleCancelDelete}
      />
    </PageContent>
  );
}

export default LibraryOptimizerProfilesPage;
