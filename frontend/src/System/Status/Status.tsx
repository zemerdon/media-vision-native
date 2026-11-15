import React, { useCallback, useState } from 'react';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import { icons, kinds } from 'Helpers/Props';
import { useRestart, useShutdown } from 'System/useSystem';
import translate from 'Utilities/String/translate';
import About from './About/About';
import DiskSpace from './DiskSpace/DiskSpace';
import Health from './Health/Health';
import MoreInfo from './MoreInfo/MoreInfo';

type LifecycleAction = 'restart' | 'shutdown';

function Status() {
  const [action, setAction] = useState<LifecycleAction | null>(null);
  const { mutate: restart } = useRestart();
  const { mutate: shutdown } = useShutdown();

  const handleCancel = useCallback(() => setAction(null), []);
  const handleRestartPress = useCallback(() => setAction('restart'), []);
  const handleShutdownPress = useCallback(() => setAction('shutdown'), []);
  const handleConfirm = useCallback(() => {
    const selected = action;
    setAction(null);

    if (selected === 'restart') {
      restart();
    } else if (selected === 'shutdown') {
      shutdown();
    }
  }, [action, restart, shutdown]);

  return (
    <PageContent title={translate('Status')}>
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarButton
            iconName={icons.RESTART}
            label="Restart Media Vision"
            onPress={handleRestartPress}
          />
          <PageToolbarButton
            iconName={icons.SHUTDOWN}
            label="Shutdown Media Vision"
            onPress={handleShutdownPress}
          />
        </PageToolbarSection>
      </PageToolbar>
      <PageContentBody>
        <Health />
        <DiskSpace />
        <About />
        <MoreInfo />
      </PageContentBody>
      <ConfirmModal
        isOpen={action !== null}
        kind={kinds.DANGER}
        title={
          action === 'shutdown'
            ? 'Shutdown Media Vision'
            : 'Restart Media Vision'
        }
        message={
          action === 'shutdown'
            ? 'Stop the Media Vision application? The native service will remain stopped until it is started by an administrator. This does not shut down the LXC or its host.'
            : 'Restart the Media Vision application? The WebUI will be temporarily unavailable.'
        }
        confirmLabel={
          action === 'shutdown'
            ? 'Shutdown Media Vision'
            : 'Restart Media Vision'
        }
        onConfirm={handleConfirm}
        onCancel={handleCancel}
      />
    </PageContent>
  );
}

export default Status;
