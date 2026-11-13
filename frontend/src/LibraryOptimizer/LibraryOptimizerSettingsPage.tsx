import { useMutation } from '@tanstack/react-query';
import React, { useEffect, useMemo, useState } from 'react';
import FieldSet from 'Components/FieldSet';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import fetchJson from 'Utilities/Fetch/fetchJson';
import getQueryPath from 'Utilities/Fetch/getQueryPath';
import styles from './LibraryOptimizerSettingsPage.css';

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

const PRESETS = ['Preserve Quality', 'Balanced', 'Maximum Savings', 'Custom'];

function newPreset(preset: number): OptimizerProfile {
  const targets = [0, 1080, 720, 0];
  const savings = [10, 20, 35, 10];

  return {
    id: 0,
    name: PRESETS[preset],
    preset,
    enabled: false,
    mode: 0,
    targetResolution: targets[preset],
    minimumSavingsPercent: savings[preset],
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

interface Props {
  manager: Manager;
}

function LibraryOptimizerSettingsPage({ manager }: Props) {
  const path =
    manager === 'series'
      ? '/series/libraryoptimizerprofile'
      : '/movie/libraryoptimizerprofile';

  // No Series-as-Movie API fallback.
  const { data, isLoading, error: loadError, refetch } = useApiQuery<
    OptimizerProfile[]
  >({ path, apiRoot: '/api/v3' });
  const profiles = useMemo(() => data ?? [], [data]);

  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [draft, setDraft] = useState<OptimizerProfile | null>(null);
  const [saveError, setSaveError] = useState<string | null>(null);

  useEffect(() => {
    if (selectedId !== null) {
      const selected = profiles.find((item) => item.id === selectedId);
      if (selected) {
        setDraft({ ...selected });
      }
    }
  }, [profiles, selectedId]);

  const mutation = useMutation({
    mutationFn: async (profile: OptimizerProfile) => {
      return fetchJson({
        path: getQueryPath(
          profile.id ? path + '/' + profile.id : path,
          '/api/v3'
        ),
        method: profile.id ? 'PUT' : 'POST',
        headers: {
          'X-Api-Key': window.MediaVision.apiKey,
          'X-MediaVision-Client': 'Media Vision',
        },
        body: profile,
      });
    },
    onSuccess: async () => {
      setSaveError(null);
      await refetch();
    },
    onError: (err: Error) => {
      setSaveError(err.message);
    },
  });

  const save = (profile: OptimizerProfile) => {
    setSaveError(null);
    // The UI may configure policies; no audit/download/replacement can run.
    mutation.mutate({
      ...profile,
      allowAutomatedDownloads: false,
      requireHumanApprovalForReplacement: true,
      mode: 0,
      enabled: false,
    });
  };

  const update = <K extends keyof OptimizerProfile>(
    key: K,
    value: OptimizerProfile[K]
  ) => {
    setDraft((current) => current && { ...current, [key]: value });
  };

  return (
    <PageContent
      title={(manager === 'series' ? 'Series' : 'Movies') + ' Library Optimizer'}
    >
      <PageContentBody>
        <div className={styles.notice} role="status">
          Profile configuration is available. Audit jobs, automatic validation,
          downloads and replacements are not enabled in this development stage.
          Saving a profile will never start a job.
        </div>
        <FieldSet legend="Optimization profiles">
          <div className={styles.presetRow}>
            {PRESETS.map((name, index) => (
              <button
                key={name}
                type="button"
                disabled={mutation.isPending}
                onClick={() => save(newPreset(index))}
              >
                Add {name}
              </button>
            ))}
          </div>

          {isLoading ? <p>Loading profiles…</p> : null}
          {loadError ? (
            <p role="alert">Profiles could not be loaded for this manager.</p>
          ) : null}
          <div className={styles.profileGrid}>
            <nav className={styles.profileList} aria-label="Optimizer profiles">
              {profiles.map((profile) => (
                <button
                  type="button"
                  key={profile.id}
                  className={
                    selectedId === profile.id ? styles.selectedProfile : ''
                  }
                  onClick={() => setSelectedId(profile.id)}
                >
                  {profile.name} · Disabled
                </button>
              ))}
              {!isLoading && profiles.length === 0 ? (
                <p>No optimizer profiles configured yet.</p>
              ) : null}
            </nav>
            {draft ? (
              <form
                className={styles.form}
                onSubmit={(event) => {
                  event.preventDefault();
                  save(draft);
                }}
              >
                <label>
                  Profile name
                  <input
                    type="text"
                    value={draft.name}
                    maxLength={90}
                    onChange={(event) => update('name', event.target.value)}
                    required
                  />
                </label>
                <label>
                  Target resolution
                  <select
                    value={draft.targetResolution}
                    onChange={(event) =>
                      update('targetResolution', Number(event.target.value))
                    }
                  >
                    <option value={0}>Preserve original or upgrade</option>
                    <option value={2160}>2160p / 4K</option>
                    <option value={1080}>1080p</option>
                    <option value={720}>720p</option>
                    <option value={480}>480p / SD</option>
                  </select>
                </label>
                <label>
                  Target video codec
                  <select
                    value={draft.targetCodec}
                    onChange={(event) =>
                      update('targetCodec', event.target.value)
                    }
                  >
                    <option value="hevc">HEVC / H.265</option>
                    <option value="av1">AV1</option>
                    <option value="h264">H.264</option>
                  </select>
                </label>
                <label>
                  Minimum storage savings (%)
                  <input
                    type="number"
                    min={0}
                    max={95}
                    value={draft.minimumSavingsPercent}
                    onChange={(event) =>
                      update('minimumSavingsPercent', Number(event.target.value))
                    }
                  />
                </label>
                <label>
                  Preferred audio channels
                  <select
                    value={draft.preferredAudio}
                    onChange={(event) =>
                      update('preferredAudio', Number(event.target.value))
                    }
                  >
                    <option value={0}>Stereo → 5.1 → 7.1</option>
                    <option value={1}>5.1 → 7.1 → Stereo</option>
                    <option value={2}>Preserve original channels</option>
                  </select>
                </label>
                <label>
                  Unverifiable candidates
                  <select
                    value={draft.uncertainResults}
                    onChange={(event) =>
                      update('uncertainResults', Number(event.target.value))
                    }
                  >
                    <option value={1}>Automatically skip</option>
                    <option value={0}>Queue for UI review</option>
                  </select>
                </label>
                <label className={styles.check}>
                  <input
                    type="checkbox"
                    checked={draft.preserveHdr}
                    onChange={(event) =>
                      update('preserveHdr', event.target.checked)
                    }
                  />
                  Preserve original HDR / Dolby Vision
                </label>
                <label className={styles.check}>
                  <input
                    type="checkbox"
                    checked={draft.requireEnglishAudio}
                    onChange={(event) =>
                      update('requireEnglishAudio', event.target.checked)
                    }
                  />
                  Require verified English audio
                </label>
                <label className={styles.check}>
                  <input
                    type="checkbox"
                    checked={draft.requireValidatedPictureQuality}
                    onChange={(event) =>
                      update(
                        'requireValidatedPictureQuality',
                        event.target.checked
                      )
                    }
                  />
                  Require automated picture-quality verification
                </label>
                <p className={styles.notice}>
                  Profiles remain disabled and audit-only. A 1080p → 720p
                  profile is an intentional quality trade-off, not a claim
                  of equivalent picture quality.
                </p>
                {saveError ? <p role="alert">{saveError}</p> : null}
                <button type="submit" disabled={mutation.isPending}>
                  {mutation.isPending ? 'Saving…' : 'Save profile settings'}
                </button>
              </form>
            ) : (
              <p>Select a profile to configure its quality controls.</p>
            )}
          </div>
        </FieldSet>
      </PageContentBody>
    </PageContent>
  );
}

export default LibraryOptimizerSettingsPage;
