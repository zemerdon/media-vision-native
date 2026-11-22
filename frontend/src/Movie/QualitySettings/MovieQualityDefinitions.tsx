import { useQueryClient } from '@tanstack/react-query';
import React, { useEffect } from 'react';
import FieldSet from 'Components/FieldSet';
import PageSectionContent from 'Components/Page/PageSectionContent';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { movieApiQueryKey } from 'Movie/movieApi';
import { useShowAdvancedSettings } from 'Settings/advancedSettingsStore';
import styles from 'Settings/Quality/Definition/QualityDefinitions.css';
import {
  OnChildStateChange,
  SetChildSave,
} from 'typings/Settings/SettingsState';
import translate from 'Utilities/String/translate';
import MovieQualityDefinition from './MovieQualityDefinition';
import {
  MOVIE_QUALITY_DEFINITION_PATH,
  useManageMovieQualityDefinitions,
} from './useMovieQualityDefinitions';

interface Props {
  isResettingQualityDefinitions: boolean;
  setChildSave: SetChildSave;
  onChildStateChange: OnChildStateChange;
}

function MovieQualityDefinitions({
  isResettingQualityDefinitions,
  setChildSave,
  onChildStateChange,
}: Props) {
  const queryClient = useQueryClient();
  const advancedSettings = useShowAdvancedSettings();
  const {
    items,
    isFetching,
    isFetched,
    isSaving,
    error,
    hasPendingChanges,
    updateDefinition,
    saveQualityDefinitions,
  } = useManageMovieQualityDefinitions();

  const wasResettingQualityDefinitions = usePrevious(
    isResettingQualityDefinitions
  );

  useEffect(() => {
    setChildSave(() => {
      saveQualityDefinitions();
    });
  }, [saveQualityDefinitions, setChildSave]);

  useEffect(() => {
    onChildStateChange({
      isSaving,
      hasPendingChanges,
    });
  }, [hasPendingChanges, isSaving, onChildStateChange]);

  useEffect(() => {
    if (wasResettingQualityDefinitions && !isResettingQualityDefinitions) {
      queryClient.invalidateQueries({
        queryKey: movieApiQueryKey(MOVIE_QUALITY_DEFINITION_PATH),
      });
    }
  }, [
    isResettingQualityDefinitions,
    queryClient,
    wasResettingQualityDefinitions,
  ]);

  return (
    <FieldSet legend={translate('QualityDefinitions')}>
      <PageSectionContent
        errorMessage={translate('QualityDefinitionsLoadError')}
        isFetching={isFetching}
        isPopulated={isFetched}
        error={error}
      >
        <div className={styles.header}>
          <div className={styles.quality}>{translate('Quality')}</div>
          <div className={styles.title}>{translate('Title')}</div>
          <div className={styles.sizeLimit}>{translate('SizeLimit')}</div>
          {advancedSettings ? (
            <div className={styles.megabytesPerMinute}>
              {translate('MegabytesPerMinute')}
            </div>
          ) : null}
        </div>

        <div className={styles.definitions}>
          {items.map((item) => {
            return (
              <MovieQualityDefinition
                key={item.id}
                {...item}
                advancedSettings={advancedSettings}
                updateDefinition={updateDefinition}
              />
            );
          })}
        </div>

        <div className={styles.sizeLimitHelpTextContainer}>
          <div className={styles.sizeLimitHelpText}>
            {translate('QualityLimitsMovieRuntimeHelpText')}
          </div>
        </div>
      </PageSectionContent>
    </FieldSet>
  );
}

export default MovieQualityDefinitions;
