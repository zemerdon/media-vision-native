import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import ReactDOM from 'react-dom';
import { useLocation } from 'react-router';
import QueueStatus from 'Activity/Queue/Status/QueueStatus';
import {
  setIsSidebarVisible,
  useAppDimension,
  useAppValue,
} from 'App/appStore';
import { IconName } from 'Components/Icon';
import IconButton from 'Components/Link/IconButton';
import Link from 'Components/Link/Link';
import OverlayScroller from 'Components/Scroller/OverlayScroller';
import Scroller from 'Components/Scroller/Scroller';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { icons } from 'Helpers/Props';
import dimensions from 'Styles/Variables/dimensions';
import HealthStatus from 'System/Status/Health/HealthStatus';
import fetchJson, { urlBase } from 'Utilities/Fetch/fetchJson';
import translate from 'Utilities/String/translate';
import Messages from './Messages/Messages';
import PageSidebarItem from './PageSidebarItem';
import styles from './PageSidebar.css';

const HEADER_HEIGHT = parseInt(dimensions.headerHeight);
const SIDEBAR_WIDTH = parseInt(dimensions.sidebarWidth);

interface SidebarItem {
  iconName?: IconName;
  title: string | (() => string);
  to: string;
  alias?: string;
  statusComponent?: React.ElementType;
  isCollapsible?: boolean;
  children?: SidebarItem[];
}

interface MvApiStatus {
  configured: boolean;
  connected: boolean;
}

const LINKS: SidebarItem[] = [
  {
    iconName: icons.SERIES_NAV,
    title: () => translate('Series'),
    to: '/',
    alias: '/series',
    isCollapsible: true,
    children: [
      {
        title: () => translate('Overview'),
        to: '/',
      },
      {
        title: () => translate('AddNew'),
        to: '/add/new',
      },
      {
        title: () => translate('LibraryImport'),
        to: '/add/import',
      },
      {
        title: 'Library Optimize',
        to: '/series/optimize',
      },
      {
        title: () => translate('Activity'),
        to: '/series/activity',
        isCollapsible: true,
        statusComponent: QueueStatus,
        children: [
          {
            title: () => translate('Queue'),
            to: '/series/activity/queue',
          },
          {
            title: () => translate('History'),
            to: '/series/activity/history',
          },
          {
            title: () => translate('Blocklist'),
            to: '/series/activity/blocklist',
          },
        ],
      },
      {
        title: () => translate('Wanted'),
        to: '/series/wanted',
        isCollapsible: true,
        children: [
          {
            title: () => translate('Missing'),
            to: '/series/wanted/missing',
          },
          {
            title: () => translate('CutoffUnmet'),
            to: '/series/wanted/cutoffunmet',
          },
        ],
      },
      {
        title: () => translate('MediaManagement'),
        to: '/series/settings/mediamanagement',
      },
      {
        title: () => translate('Profiles'),
        to: '/series/settings/profiles',
      },
      {
        title: () => translate('Quality'),
        to: '/series/settings/quality',
      },
      {
        title: () => translate('CustomFormats'),
        to: '/series/settings/customformats',
      },
      {
        title: () => translate('Indexers'),
        to: '/series/settings/indexers',
      },
      {
        title: () => translate('DownloadClients'),
        to: '/series/settings/downloadclients',
      },
      {
        title: () => translate('Metadata'),
        to: '/series/settings/metadata',
      },
      {
        title: () => translate('MetadataSource'),
        to: '/series/settings/metadatasource',
      },
      {
        title: () => translate('Tags'),
        to: '/series/settings/tags',
      },
    ],
  },
  {
    iconName: icons.EPISODE_FILE,
    title: () => translate('Movies'),
    to: '/movies',
    isCollapsible: true,
    children: [
      {
        title: () => translate('Overview'),
        to: '/movies',
      },
      {
        title: () => translate('AddNew'),
        to: '/movies/add',
      },
      {
        title: () => translate('LibraryImport'),
        to: '/movies/import',
      },
      {
        title: 'Library Optimize',
        to: '/movies/optimize',
      },
      {
        title: () => translate('Activity'),
        to: '/movies/activity',
        isCollapsible: true,
        children: [
          {
            title: () => translate('Queue'),
            to: '/movies/activity/queue',
          },
          {
            title: () => translate('History'),
            to: '/movies/activity/history',
          },
          {
            title: () => translate('Blocklist'),
            to: '/movies/activity/blocklist',
          },
        ],
      },
      {
        title: () => translate('Wanted'),
        to: '/movies/wanted',
        isCollapsible: true,
        children: [
          {
            title: () => translate('Missing'),
            to: '/movies/wanted/missing',
          },
          {
            title: () => translate('CutoffUnmet'),
            to: '/movies/wanted/cutoffunmet',
          },
        ],
      },
      {
        title: () => translate('MediaManagement'),
        to: '/movies/settings/mediamanagement',
      },
      {
        title: () => translate('Profiles'),
        to: '/movies/settings/profiles',
      },
      {
        title: () => translate('Quality'),
        to: '/movies/settings/quality',
      },
      {
        title: () => translate('CustomFormats'),
        to: '/movies/settings/customformats',
      },
      {
        title: () => translate('Indexers'),
        to: '/movies/settings/indexers',
      },
      {
        title: () => translate('DownloadClients'),
        to: '/movies/settings/downloadclients',
      },
      {
        title: () => translate('Metadata'),
        to: '/movies/settings/metadata',
      },
      {
        title: () => translate('MetadataSource'),
        to: '/movies/settings/metadatasource',
      },
      {
        title: () => translate('Tags'),
        to: '/movies/settings/tags',
      },
    ],
  },
  {
    iconName: icons.MV_API,
    title: 'MV API',
    to: '/mvapi',
    isCollapsible: true,
    children: [
      { title: 'Overview', to: '/mvapi/overview' },
      { title: 'API Keys', to: '/mvapi/keys' },
      { title: 'IMDb Database', to: '/mvapi/database' },
      { title: 'Lookup Activity', to: '/mvapi/activity' },
      { title: 'Artwork', to: '/mvapi/artwork' },
    ],
  },
  {
    iconName: icons.SYSTEM,
    title: () => translate('System'),
    to: '/system/status',
    isCollapsible: true,
    children: [
      {
        title: () => translate('Ui'),
        to: '/settings/ui',
      },
      {
        title: () => translate('Application'),
        to: '/system/application',
      },
      {
        title: () => translate('Status'),
        to: '/system/status',
        statusComponent: HealthStatus,
      },
      {
        title: () => translate('Tasks'),
        to: '/system/tasks',
      },
      {
        title: () => translate('Backup'),
        to: '/system/backup',
      },
      {
        title: () => translate('Updates'),
        to: '/system/updates',
      },
      {
        title: () => translate('Events'),
        to: '/system/events',
      },
      {
        title: () => translate('LogFiles'),
        to: '/system/logs/files',
      },
      {
        title: 'About',
        to: '/system/about',
      },
    ],
  },
];

function itemMatchesPath(item: SidebarItem, pathname: string) {
  if (item.to === pathname) {
    return true;
  }

  if (
    item.to !== '/' &&
    pathname.startsWith(item.to.endsWith('/') ? item.to : `${item.to}/`)
  ) {
    return true;
  }

  if (
    item.alias &&
    (pathname === item.alias || pathname.startsWith(`${item.alias}/`))
  ) {
    return true;
  }

  return false;
}

function hasActiveChildLink(item: SidebarItem, pathname: string): boolean {
  return (
    item.children?.some(
      (child) =>
        itemMatchesPath(child, pathname) || hasActiveChildLink(child, pathname)
    ) ?? false
  );
}

function findFirstStatusComponent(
  item: SidebarItem
): React.ElementType | undefined {
  if (item.statusComponent) {
    return item.statusComponent;
  }

  for (const child of item.children ?? []) {
    const status = findFirstStatusComponent(child);

    if (status) {
      return status;
    }
  }

  return undefined;
}

function addActiveCollapsibleKeys(
  item: SidebarItem,
  pathname: string,
  keys: Set<string>
) {
  const activeChild = hasActiveChildLink(item, pathname);

  if (item.isCollapsible && activeChild && pathname !== item.to) {
    keys.add(item.to);
  }

  for (const child of item.children ?? []) {
    if (
      itemMatchesPath(child, pathname) ||
      hasActiveChildLink(child, pathname)
    ) {
      addActiveCollapsibleKeys(child, pathname, keys);
    }
  }
}

function getTopLevelHeadingSection(
  path: string,
  depth: number
): 'series' | 'movies' | 'mvapi' | 'system' | undefined {
  if (depth !== 0) return undefined;

  switch (path) {
    case '/':
      return 'series';
    case '/movies':
      return 'movies';
    case '/system/status':
      return 'system';
    case '/mvapi':
      return 'mvapi';
    default:
      return undefined;
  }
}

function PageSidebar() {
  const isSidebarVisible = useAppValue('isSidebarVisible');
  const isCompactLayout = useAppDimension('isMediumScreen');
  const location = useLocation();
  const sidebarRef = useRef(null);
  const touchStartX = useRef<number | null>(null);
  const touchStartY = useRef<number | null>();
  const wasSidebarVisible = usePrevious(isSidebarVisible);

  const [sidebarTransform, setSidebarTransform] = useState<{
    transition: string;
    transform: number;
  }>({
    transition: 'none',
    transform: isSidebarVisible ? 0 : SIDEBAR_WIDTH * -1,
  });

  const [expandedLinks, setExpandedLinks] = useState<Set<string>>(
    () => new Set()
  );
  const [mvApiConnected, setMvApiConnected] = useState(false);

  useEffect(() => {
    let alive = true;
    let inFlight = false;
    let consecutiveFailures = 0;

    const refresh = () => {
      // A slow or queued health check must neither overlap another check
      // nor immediately hide a previously working MV API sidebar.
      if (inFlight) return;
      inFlight = true;
      fetchJson<MvApiStatus, void>({
        path: `${urlBase}/api/v3/mvapi/status`,
        headers: { 'X-Api-Key': window.MediaVision.apiKey },
        timeout: 35000,
      })
        .then((status) => {
          if (!alive) return;

          if (!status.configured) {
            consecutiveFailures = 0;
            setMvApiConnected(false);
          } else if (status.connected) {
            consecutiveFailures = 0;
            setMvApiConnected(true);
          } else if (++consecutiveFailures >= 3) {
            setMvApiConnected(false);
          }
        })
        .catch(() => {
          if (alive && ++consecutiveFailures >= 3) {
            setMvApiConnected(false);
          }
        })
        .finally(() => {
          inFlight = false;
        });
    };

    const connectionChanged = () => {
      consecutiveFailures = 0;
      refresh();
    };

    const onVisible = () => {
      if (document.visibilityState === 'visible') refresh();
    };

    refresh();
    window.addEventListener('mv-api-connection-changed', connectionChanged);
    document.addEventListener('visibilitychange', onVisible);
    const timer = window.setInterval(refresh, 30000);

    return () => {
      alive = false;
      window.removeEventListener(
        'mv-api-connection-changed',
        connectionChanged
      );
      document.removeEventListener('visibilitychange', onVisible);
      window.clearInterval(timer);
    };
  }, []);

  const { pathname } = location;

  const activeParent = useMemo(() => {
    return (
      LINKS.find(
        (link) =>
          itemMatchesPath(link, pathname) || hasActiveChildLink(link, pathname)
      )?.to ?? LINKS[0].to
    );
  }, [pathname]);

  const handleToggleLink = useCallback((to: string) => {
    setExpandedLinks((current) => {
      const next = new Set(current);

      if (next.has(to)) {
        next.delete(to);
      } else {
        next.add(to);
      }

      return next;
    });
  }, []);

  const handleWindowClick = useCallback(
    (event: MouseEvent) => {
      const sidebar = ReactDOM.findDOMNode(sidebarRef.current);
      const toggleButton = document.getElementById('sidebar-toggle-button');
      const target = event.target;

      if (!sidebar) {
        return;
      }

      if (
        target instanceof Node &&
        !sidebar.contains(target) &&
        !toggleButton?.contains(target) &&
        isSidebarVisible
      ) {
        event.preventDefault();
        event.stopPropagation();
        setIsSidebarVisible({ isSidebarVisible: false });
      }
    },
    [isSidebarVisible]
  );

  const handleItemPress = useCallback(() => {
    if (isCompactLayout) {
      setIsSidebarVisible({ isSidebarVisible: false });
    }
  }, [isCompactLayout]);

  const handleTouchStart = useCallback(
    (event: TouchEvent) => {
      const touches = event.touches;
      const x = touches[0].pageX;
      const y = touches[0].pageY;

      if (touches.length !== 1) {
        return;
      }

      if (isSidebarVisible && (x > 210 || x < 180)) {
        return;
      } else if (!isSidebarVisible && x > 40) {
        return;
      }

      touchStartX.current = x;
      touchStartY.current = y;
    },
    [isSidebarVisible]
  );

  const handleTouchMove = useCallback((event: TouchEvent) => {
    const touches = event.touches;
    const currentTouchX = touches[0].pageX;

    if (!touchStartX.current) {
      return;
    }

    if (Math.abs(touchStartX.current - currentTouchX) < 40) {
      return;
    }

    const transform = Math.min(currentTouchX - SIDEBAR_WIDTH, 0);

    setSidebarTransform({
      transition: 'none',
      transform,
    });
  }, []);

  const handleTouchEnd = useCallback(
    (event: TouchEvent) => {
      const touches = event.changedTouches;
      const currentTouch = touches[0].pageX;

      if (!touchStartX.current) {
        return;
      }

      if (currentTouch > touchStartX.current && currentTouch > 50) {
        setSidebarTransform({
          transition: 'none',
          transform: 0,
        });
      } else if (currentTouch < touchStartX.current && currentTouch < 80) {
        setSidebarTransform({
          transition: 'transform 50ms ease-in-out',
          transform: SIDEBAR_WIDTH * -1,
        });
      } else {
        setSidebarTransform({
          transition: 'none',
          transform: isSidebarVisible ? 0 : SIDEBAR_WIDTH * -1,
        });
      }

      touchStartX.current = null;
      touchStartY.current = null;
    },
    [isSidebarVisible]
  );

  const handleTouchCancel = useCallback(() => {
    touchStartX.current = null;
    touchStartY.current = null;
  }, []);

  const handleSidebarClosePress = useCallback(() => {
    setIsSidebarVisible({ isSidebarVisible: false });
  }, []);

  useEffect(() => {
    if (isCompactLayout) {
      window.addEventListener('click', handleWindowClick, { capture: true });
      window.addEventListener('touchstart', handleTouchStart);
      window.addEventListener('touchmove', handleTouchMove);
      window.addEventListener('touchend', handleTouchEnd);
      window.addEventListener('touchcancel', handleTouchCancel);
    }

    return () => {
      window.removeEventListener('click', handleWindowClick, { capture: true });
      window.removeEventListener('touchstart', handleTouchStart);
      window.removeEventListener('touchmove', handleTouchMove);
      window.removeEventListener('touchend', handleTouchEnd);
      window.removeEventListener('touchcancel', handleTouchCancel);
    };
  }, [
    isCompactLayout,
    handleWindowClick,
    handleTouchStart,
    handleTouchMove,
    handleTouchEnd,
    handleTouchCancel,
  ]);

  useEffect(() => {
    if (wasSidebarVisible !== isSidebarVisible) {
      setSidebarTransform({
        transition: 'none',
        transform: isSidebarVisible ? 0 : SIDEBAR_WIDTH * -1,
      });
    } else if (sidebarTransform.transform === 0 && !isSidebarVisible) {
      setIsSidebarVisible({ isSidebarVisible: true });
    } else if (
      sidebarTransform.transform === -SIDEBAR_WIDTH &&
      isSidebarVisible
    ) {
      setIsSidebarVisible({ isSidebarVisible: false });
    }
  }, [sidebarTransform, isSidebarVisible, wasSidebarVisible]);

  useEffect(() => {
    const keys = new Set<string>();

    for (const link of LINKS) {
      if (
        itemMatchesPath(link, pathname) ||
        hasActiveChildLink(link, pathname)
      ) {
        addActiveCollapsibleKeys(link, pathname, keys);
      }
    }

    if (!keys.size) {
      return;
    }

    setExpandedLinks((current) => {
      const next = new Set(current);

      for (const key of keys) {
        next.add(key);
      }

      return next;
    });
  }, [pathname]);

  const containerStyle = useMemo(() => {
    if (!isCompactLayout) {
      return undefined;
    }

    return {
      transition: sidebarTransform.transition ?? 'none',
      transform: `translateX(${sidebarTransform.transform}px)`,
    };
  }, [isCompactLayout, sidebarTransform]);

  const ScrollerComponent = isCompactLayout ? Scroller : OverlayScroller;

  function renderSidebarItem(
    link: SidebarItem,
    depth = 0,
    submenuSection?: 'series' | 'movies' | 'mvapi' | 'system'
  ): React.ReactNode {
    const isOfflineMvApi = link.to === '/mvapi' && !mvApiConnected;
    const visibleChildren = isOfflineMvApi
      ? link.children?.filter((child) => child.to === '/mvapi/overview')
      : link.children;
    const hasChildren = !!visibleChildren?.length;
    const hasActiveChild = hasActiveChildLink(link, pathname);
    const isActive = !hasChildren && itemMatchesPath(link, pathname);
    const isActiveParent =
      hasChildren &&
      (hasActiveChild ||
        (depth === 0 && link.to === activeParent) ||
        itemMatchesPath(link, pathname));

    const isExpanded = link.isCollapsible
      ? expandedLinks.has(link.to)
      : hasChildren && isActiveParent;

    const StatusComponent =
      link.statusComponent ?? findFirstStatusComponent(link);

    return (
      <PageSidebarItem
        key={link.to}
        iconName={link.iconName}
        title={link.title}
        to={link.to}
        depth={depth}
        statusComponent={StatusComponent}
        isActive={isActive}
        isActiveParent={isActiveParent}
        headingSection={getTopLevelHeadingSection(link.to, depth)}
        submenuSection={depth > 0 ? submenuSection : undefined}
        isParentItem={hasChildren}
        isUnavailable={isOfflineMvApi}
        isCollapsible={link.isCollapsible}
        isExpanded={isExpanded}
        toggleKey={link.to}
        onToggle={handleToggleLink}
        onPress={link.isCollapsible ? undefined : handleItemPress}
      >
        {hasChildren && isExpanded
          ? visibleChildren?.map((child) =>
              renderSidebarItem(
                child,
                depth + 1,
                depth === 0
                  ? getTopLevelHeadingSection(link.to, depth)
                  : submenuSection
              )
            )
          : null}
      </PageSidebarItem>
    );
  }

  return (
    <nav
      ref={sidebarRef}
      className={
        !isCompactLayout && !isSidebarVisible
          ? `${styles.sidebarContainer} ${styles.sidebarCollapsed}`
          : styles.sidebarContainer
      }
      style={containerStyle}
      aria-hidden={!isCompactLayout && !isSidebarVisible}
      aria-label={translate('MainNavigation')}
    >
      {isCompactLayout ? (
        <div className={styles.sidebarHeader}>
          <div className={styles.logoContainer}>
            <Link className={styles.logoLink} to="/" aria-label="Media Vision">
              <span className={styles.logo} aria-hidden={true}>
                ▶
              </span>
            </Link>
          </div>

          <IconButton
            className={styles.sidebarCloseButton}
            name={icons.CLOSE}
            aria-label={translate('Close')}
            size={20}
            onPress={handleSidebarClosePress}
          />
        </div>
      ) : null}

      <ScrollerComponent
        className={styles.sidebar}
        scrollDirection="vertical"
        style={{
          height: `${window.innerHeight - HEADER_HEIGHT}px`,
        }}
      >
        <div>{LINKS.map((link) => renderSidebarItem(link))}</div>

        <Messages />
      </ScrollerComponent>
    </nav>
  );
}

export default PageSidebar;
