import React from 'react';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormInputHelpText from 'Components/Form/FormInputHelpText';
import FormLabel from 'Components/Form/FormLabel';
import { inputTypes } from 'Helpers/Props';
import styles from 'Settings/Notifications/Notifications/NotificationEventItems.css';
import { CheckInputChanged } from 'typings/inputs';
import { PendingSection } from 'typings/pending';
import translate from 'Utilities/String/translate';
import { MovieNotificationModel } from './useMovieConnections';

interface MovieNotificationEventItemsProps {
  item: PendingSection<MovieNotificationModel>;
  onInputChange: (change: CheckInputChanged) => void;
}

function MovieNotificationEventItems({
  item,
  onInputChange,
}: MovieNotificationEventItemsProps) {
  const {
    onGrab,
    onDownload,
    onUpgrade,
    onRename,
    onMovieAdded,
    onMovieDelete,
    onMovieFileDelete,
    onMovieFileDeleteForUpgrade,
    onHealthIssue,
    includeHealthWarnings,
    onHealthRestored,
    onApplicationUpdate,
    supportsOnGrab,
    supportsOnDownload,
    supportsOnUpgrade,
    supportsOnRename,
    supportsOnMovieAdded,
    supportsOnMovieDelete,
    supportsOnMovieFileDelete,
    supportsOnMovieFileDeleteForUpgrade,
    supportsOnHealthIssue,
    supportsOnHealthRestored,
    supportsOnApplicationUpdate,
  } = item;

  return (
    <FormGroup>
      <FormLabel>{translate('NotificationTriggers')}</FormLabel>

      <div>
        <FormInputHelpText
          text={translate('MovieNotificationTriggersHelpText')}
        />

        <div className={styles.events}>
          <div>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="onGrab"
              helpText={translate('OnGrab')}
              isDisabled={!supportsOnGrab.value}
              {...onGrab}
              onChange={onInputChange}
            />
          </div>

          <div>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="onDownload"
              helpText={translate('OnFileImport')}
              isDisabled={!supportsOnDownload.value}
              {...onDownload}
              onChange={onInputChange}
            />
          </div>

          {onDownload.value ? (
            <div>
              <FormInputGroup
                type={inputTypes.CHECK}
                name="onUpgrade"
                helpText={translate('OnFileUpgrade')}
                isDisabled={!supportsOnUpgrade.value}
                {...onUpgrade}
                onChange={onInputChange}
              />
            </div>
          ) : null}

          <div>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="onRename"
              helpText={translate('OnRename')}
              isDisabled={!supportsOnRename.value}
              {...onRename}
              onChange={onInputChange}
            />
          </div>

          <div>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="onMovieAdded"
              helpText={translate('OnMovieAdded')}
              isDisabled={!supportsOnMovieAdded.value}
              {...onMovieAdded}
              onChange={onInputChange}
            />
          </div>

          <div>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="onMovieDelete"
              helpText={translate('OnMovieDelete')}
              isDisabled={!supportsOnMovieDelete.value}
              {...onMovieDelete}
              onChange={onInputChange}
            />
          </div>

          <div>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="onMovieFileDelete"
              helpText={translate('OnMovieFileDelete')}
              isDisabled={!supportsOnMovieFileDelete.value}
              {...onMovieFileDelete}
              onChange={onInputChange}
            />
          </div>

          {onMovieFileDelete.value ? (
            <div>
              <FormInputGroup
                type={inputTypes.CHECK}
                name="onMovieFileDeleteForUpgrade"
                helpText={translate('OnMovieFileDeleteForUpgrade')}
                isDisabled={!supportsOnMovieFileDeleteForUpgrade.value}
                {...onMovieFileDeleteForUpgrade}
                onChange={onInputChange}
              />
            </div>
          ) : null}

          <div>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="onHealthIssue"
              helpText={translate('OnHealthIssue')}
              isDisabled={!supportsOnHealthIssue.value}
              {...onHealthIssue}
              onChange={onInputChange}
            />
          </div>

          <div>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="onHealthRestored"
              helpText={translate('OnHealthRestored')}
              isDisabled={!supportsOnHealthRestored.value}
              {...onHealthRestored}
              onChange={onInputChange}
            />
          </div>

          {onHealthIssue.value || onHealthRestored.value ? (
            <div>
              <FormInputGroup
                type={inputTypes.CHECK}
                name="includeHealthWarnings"
                helpText={translate('IncludeHealthWarnings')}
                isDisabled={!supportsOnHealthIssue.value}
                {...includeHealthWarnings}
                onChange={onInputChange}
              />
            </div>
          ) : null}

          <div>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="onApplicationUpdate"
              helpText={translate('OnApplicationUpdate')}
              isDisabled={!supportsOnApplicationUpdate.value}
              {...onApplicationUpdate}
              onChange={onInputChange}
            />
          </div>
        </div>
      </div>
    </FormGroup>
  );
}

export default MovieNotificationEventItems;
