import React from 'react';
import Link from 'Components/Link/Link';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import translate from 'Utilities/String/translate';
import SettingsToolbar from './SettingsToolbar';
import styles from './Settings.css';

function Settings() {
  return (
    <PageContent title={translate('Settings')}>
      <SettingsToolbar hasPendingChanges={false} />

      <PageContentBody>
        <Link className={styles.link} to="/settings/ui">
          {translate('Ui')}
        </Link>

        <div className={styles.summary}>{translate('UiSettingsSummary')}</div>
      </PageContentBody>
    </PageContent>
  );
}

export default Settings;
