import React from 'react';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import styles from './LoadingPage.css';

const mediaVisionLogo = `${window.MediaVision.urlBase}/Content/Images/media-vision-logo.png`;

function LoadingPage() {
  return (
    <div className={styles.page}>
      <img
        className={styles.logoFull}
        src={mediaVisionLogo}
        alt="Media Vision Logo"
      />
      <LoadingIndicator />
    </div>
  );
}

export default LoadingPage;
