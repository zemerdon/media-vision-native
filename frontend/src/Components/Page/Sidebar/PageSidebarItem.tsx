import classNames from 'classnames';
import React, { useCallback } from 'react';
import Icon, { IconName } from 'Components/Icon';
import Link from 'Components/Link/Link';
import styles from './PageSidebarItem.css';

export interface PageSidebarItemProps {
  iconName?: IconName;
  title: string | (() => string);
  to?: string;
  isActive?: boolean;
  isActiveParent?: boolean;
  isParentItem?: boolean;
  isUnavailable?: boolean;
  isCollapsible?: boolean;
  isExpanded?: boolean;
  toggleKey?: string;
  depth?: number;
  statusComponent?: React.ElementType;
  children?: React.ReactNode;
  headingSection?: 'series' | 'movies' | 'mvapi' | 'system';
  submenuSection?: 'series' | 'movies' | 'mvapi' | 'system';
  onPress?: () => void;
  onToggle?: (key: string) => void;
}

function PageSidebarItem({
  iconName,
  title,
  to,
  isActive,
  isActiveParent,
  depth = 0,
  isParentItem = false,
  isUnavailable = false,
  isCollapsible = false,
  isExpanded = false,
  toggleKey,
  statusComponent: StatusComponent,
  children,
  onPress,
  headingSection,
  submenuSection,
  onToggle,
}: PageSidebarItemProps) {
  const handlePress = useCallback(() => {
    if (isCollapsible && toggleKey) {
      onToggle?.(toggleKey);
      return;
    }

    if (depth > 0 || !isParentItem) {
      onPress?.();
    }
  }, [depth, isCollapsible, isParentItem, onPress, onToggle, toggleKey]);

  let linkClass = styles.link;

  if (depth === 1) {
    linkClass = styles.childLink;
  } else if (depth > 1) {
    linkClass = styles.grandchildLink;
  }

  return (
    <div
      className={classNames(
        styles.item,
        isUnavailable && styles.unavailable,
        isActiveParent && styles.isActiveItem,
        headingSection === 'series' && styles.seriesHeading,
        headingSection === 'movies' && styles.moviesHeading,
        headingSection === 'mvapi' && styles.mvapiHeading,
        submenuSection === 'series' && styles.seriesSubmenu,
        submenuSection === 'movies' && styles.moviesSubmenu,
        submenuSection === 'mvapi' && styles.mvapiSubmenu,
        submenuSection === 'system' && styles.systemSubmenu,
        headingSection === 'system' && styles.systemHeading
      )}
    >
      <Link
        className={classNames(
          linkClass,
          isActiveParent && styles.isActiveParentLink,
          isActive && styles.isActiveLink
        )}
        to={isCollapsible ? undefined : to}
        aria-current={isActive ? 'page' : undefined}
        onPress={handlePress}
      >
        {!!iconName && (
          <span className={styles.iconContainer}>
            <Icon name={iconName} aria-hidden={true} />
          </span>
        )}

        <span className={styles.title}>
          <span>{typeof title === 'function' ? title() : title}</span>

          {isCollapsible ? (
            <span
              className={styles.collapseIndicator}
              style={{
                transform: isExpanded ? 'rotate(45deg)' : 'rotate(-45deg)',
              }}
              aria-hidden={true}
            />
          ) : null}
        </span>

        {!!StatusComponent && (
          <span className={styles.status}>
            <StatusComponent />
          </span>
        )}
      </Link>

      {children}
    </div>
  );
}

export default PageSidebarItem;
