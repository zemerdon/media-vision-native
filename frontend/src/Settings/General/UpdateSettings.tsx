import React from 'react';
import FieldSet from 'Components/FieldSet';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import { inputTypes, sizes } from 'Helpers/Props';
import { useShowAdvancedSettings } from 'Settings/advancedSettingsStore';
import { useSystemStatusData } from 'System/Status/useSystemStatus';
import { InputChanged } from 'typings/inputs';
import { PendingSection } from 'typings/pending';
import translate from 'Utilities/String/translate';
import { GeneralSettingsModel } from './useGeneralSettings';

const channelValues = ['stable', 'develop'];

interface UpdateSettingsProps {
  branch: PendingSection<GeneralSettingsModel>['branch'];
  updateAutomatically: PendingSection<GeneralSettingsModel>['updateAutomatically'];
  onInputChange: (change: InputChanged) => void;
}

function UpdateSettings({
  branch,
  updateAutomatically,
  onInputChange,
}: UpdateSettingsProps) {
  const showAdvancedSettings = useShowAdvancedSettings();
  const { packageUpdateMechanism } = useSystemStatusData();

  if (!showAdvancedSettings) {
    return null;
  }

  const usingExternalUpdateMechanism = packageUpdateMechanism !== 'builtIn';

  return (
    <FieldSet legend={translate('Updates')}>
      <FormGroup advancedSettings={showAdvancedSettings} isAdvanced={true}>
        <FormLabel>{translate('UpdateChannel')}</FormLabel>

        <FormInputGroup
          type={inputTypes.AUTO_COMPLETE}
          name="branch"
          helpText={
            usingExternalUpdateMechanism
              ? translate('UpdateChannelExternalHelpText')
              : translate('UpdateChannelHelpText')
          }
          {...branch}
          values={channelValues}
          readOnly={usingExternalUpdateMechanism}
          onChange={onInputChange}
        />
      </FormGroup>

      <FormGroup
        advancedSettings={showAdvancedSettings}
        isAdvanced={true}
        size={sizes.MEDIUM}
      >
        <FormLabel>{translate('Automatic')}</FormLabel>

        <FormInputGroup
          type={inputTypes.CHECK}
          name="updateAutomatically"
          helpText={translate('UpdateAutomaticallyHelpText')}
          helpTextWarning={
            packageUpdateMechanism === 'docker'
              ? translate('AutomaticUpdatesDisabledDocker')
              : undefined
          }
          onChange={onInputChange}
          {...updateAutomatically}
        />
      </FormGroup>
    </FieldSet>
  );
}

export default UpdateSettings;
