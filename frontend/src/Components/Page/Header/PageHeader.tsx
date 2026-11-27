import React, { useCallback, useEffect, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { toggleIsSidebarVisible, useAppValue } from 'App/appStore';
import IconButton from 'Components/Link/IconButton';
import Link from 'Components/Link/Link';
import useKeyboardShortcuts from 'Helpers/Hooks/useKeyboardShortcuts';
import { icons } from 'Helpers/Props';
import {
  normaliseAppName,
  normaliseBrandFontSize,
  normaliseWordColors,
  useBrandingPreview,
} from 'Settings/UI/uiBranding';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import KeyboardShortcutsModal from './KeyboardShortcutsModal';
import MovieSearchInput from './MovieSearchInput';
import PageHeaderActionsMenu from './PageHeaderActionsMenu';
import { getHeaderSearchManager } from './searchVisibility';
import SeriesSearchInput from './SeriesSearchInput';
import styles from './PageHeader.css';

function PageHeader() {
  const [isKeyboardShortcutsModalOpen, setIsKeyboardShortcutsModalOpen] =
    useState(false);

  const { bindShortcut, unbindShortcut } = useKeyboardShortcuts();
  const isSidebarVisible = useAppValue('isSidebarVisible');
  const { pathname } = useLocation();
  const navigate = useNavigate();
  const isSeriesTitleReviewPage =
    pathname === '/series/titles/imdb' || pathname === '/series/titles/tvdb';
  const handleTitleReviewBack = useCallback(() => {
    const historyIndex = window.history.state?.idx;

    if (typeof historyIndex === 'number' && historyIndex > 0) {
      navigate(-1);
    } else {
      navigate('/add/import');
    }
  }, [navigate]);
  const savedBranding = useUiSettingsValues();
  const draftBranding = useBrandingPreview();
  const customName = normaliseAppName(
    draftBranding?.name ?? savedBranding?.customAppName
  );
  const colors = normaliseWordColors(
    draftBranding?.wordColors ?? savedBranding?.customAppWordColors
  );
  const brandFontSize = normaliseBrandFontSize(
    draftBranding?.fontSize ?? savedBranding?.customAppNameFontSize
  );
  const searchManager = getHeaderSearchManager(pathname);

  const handleSidebarToggle = useCallback(() => {
    toggleIsSidebarVisible();
  }, []);

  const handleOpenKeyboardShortcutsModal = useCallback(() => {
    setIsKeyboardShortcutsModalOpen(true);
  }, []);

  const handleKeyboardShortcutsModalClose = useCallback(() => {
    setIsKeyboardShortcutsModalOpen(false);
  }, []);

  useEffect(() => {
    bindShortcut(
      'openKeyboardShortcutsModal',
      handleOpenKeyboardShortcutsModal
    );

    return () => {
      unbindShortcut('openKeyboardShortcutsModal');
    };
  }, [handleOpenKeyboardShortcutsModal, bindShortcut, unbindShortcut]);

  return (
    <div className={styles.header}>
      <div className={styles.logoContainer}>
        <Link className={styles.logoLink} to="/">
          <span className={styles.logo} aria-hidden="true">
            ▶
          </span>
          <span
            className={styles.brandTitle}
            title={customName}
            style={{ fontSize: `${brandFontSize}px` }}
          >
            {customName
              .split(/\s+/)
              .slice(0, 7)
              .map((word, index) => (
                <React.Fragment key={index}>
                  {index > 0 ? ' ' : null}
                  <span style={{ color: colors[index] }}>{word}</span>
                </React.Fragment>
              ))}
          </span>
        </Link>
      </div>

      <div className={styles.sidebarToggleContainer}>
        <IconButton
          id="sidebar-toggle-button"
          name={icons.NAVBAR_COLLAPSE}
          aria-label={
            isSidebarVisible ? 'Collapse navigation' : 'Expand navigation'
          }
          onPress={handleSidebarToggle}
        />
      </div>

      {isSeriesTitleReviewPage ? (
        <div className={styles.titleReviewBackContainer}>
          <IconButton
            name={icons.ARROW_LEFT}
            aria-label="Back to Series Library Import"
            title="Back to Series Library Import"
            onPress={handleTitleReviewBack}
          />
        </div>
      ) : null}

      {searchManager === 'movies' ? <MovieSearchInput /> : null}
      {searchManager === 'series' ? <SeriesSearchInput /> : null}

      <div className={styles.right}>
        <PageHeaderActionsMenu
          onKeyboardShortcutsPress={handleOpenKeyboardShortcutsModal}
        />
      </div>

      <KeyboardShortcutsModal
        isOpen={isKeyboardShortcutsModalOpen}
        onModalClose={handleKeyboardShortcutsModalClose}
      />
    </div>
  );
}

export default PageHeader;
