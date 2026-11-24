import React, { useCallback } from 'react';
import Icon from 'Components/Icon';
import Menu from 'Components/Menu/Menu';
import MenuButton from 'Components/Menu/MenuButton';
import MenuContent from 'Components/Menu/MenuContent';
import MenuItem from 'Components/Menu/MenuItem';
import MenuItemSeparator from 'Components/Menu/MenuItemSeparator';
import { align, icons, kinds } from 'Helpers/Props';
import {
  normalisePowerStyle,
  useBrandingPreview,
} from 'Settings/UI/uiBranding';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import { useSystemStatusData } from 'System/Status/useSystemStatus';
import { useRestart, useShutdown } from 'System/useSystem';
import translate from 'Utilities/String/translate';
import PowerMenuIcon from './PowerMenuIcon';
import styles from './PageHeaderActionsMenu.css';

interface PageHeaderActionsMenuProps {
  onKeyboardShortcutsPress(): void;
}

function PageHeaderActionsMenu(props: PageHeaderActionsMenuProps) {
  const { onKeyboardShortcutsPress } = props;

  const { authentication, isContainerized } = useSystemStatusData();
  const savedBranding = useUiSettingsValues();
  const draftBranding = useBrandingPreview();
  const powerStyle = normalisePowerStyle(
    draftBranding?.icon ?? savedBranding?.headerPowerIconStyle
  );
  const { mutate: restart } = useRestart();
  const { mutate: shutdown } = useShutdown();

  const showSignOut = authentication === 'forms' || authentication === 'oidc';

  const handleRestartPress = useCallback(() => {
    restart();
  }, [restart]);

  const handleShutdownPress = useCallback(() => {
    shutdown();
  }, [shutdown]);

  return (
    <div>
      <Menu alignMenu={align.RIGHT}>
        <MenuButton className={styles.menuButton} aria-label="Application menu">
          <PowerMenuIcon styleName={powerStyle} />
        </MenuButton>

        <MenuContent>
          <MenuItem onPress={onKeyboardShortcutsPress}>
            <Icon className={styles.itemIcon} name={icons.KEYBOARD} />
            {translate('KeyboardShortcuts')}
          </MenuItem>

          <MenuItemSeparator />

          <MenuItem onPress={handleRestartPress}>
            <Icon className={styles.itemIcon} name={icons.RESTART} />
            {translate('Restart')}
          </MenuItem>

          {isContainerized ? null : (
            <MenuItem onPress={handleShutdownPress}>
              <Icon
                className={styles.itemIcon}
                name={icons.SHUTDOWN}
                kind={kinds.DANGER}
              />
              {translate('Shutdown')}
            </MenuItem>
          )}

          {showSignOut ? (
            <>
              <MenuItemSeparator />

              <MenuItem
                to={`${window.MediaVision.urlBase}/logout`}
                noRouter={true}
              >
                <Icon className={styles.itemIcon} name={icons.LOGOUT} />
                {translate('Logout')}
              </MenuItem>
            </>
          ) : null}
        </MenuContent>
      </Menu>
    </div>
  );
}

export default PageHeaderActionsMenu;
