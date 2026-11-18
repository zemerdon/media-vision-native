import React, { useCallback } from 'react';
import Icon from 'Components/Icon';
import MonitorToggleButton from 'Components/MonitorToggleButton';
import StatusIndicator from 'Components/StatusIndicator';
import VirtualTableRowCell from 'Components/Table/Cells/TableRowCell';
import { icons } from 'Helpers/Props';
import { useSetMovieMonitored } from 'Movie/useMovies';
import styles from 'Series/Index/Table/SeriesStatusCell.css';
import translate from 'Utilities/String/translate';

interface Props {
  className: string;
  movieId: number;
  monitored: boolean;
  movieFileCount: number;
  isDownloading: boolean;
  isSelectMode: boolean;
  component?: React.ElementType;
}

function MovieStatusCell({
  className,
  movieId,
  monitored,
  movieFileCount,
  isDownloading,
  isSelectMode,
  component: Component = VirtualTableRowCell,
  ...otherProps
}: Props) {
  const { setMovieMonitored, isSettingMovieMonitored } =
    useSetMovieMonitored(movieId);

  const onMonitoredPress = useCallback(() => {
    setMovieMonitored({ monitored: !monitored });
  }, [monitored, setMovieMonitored]);

  let stateIcon = icons.FILE_MISSING;
  let stateLabel = translate('Missing');

  if (isDownloading) {
    stateIcon = icons.DOWNLOADING;
    stateLabel = translate('Downloading');
  } else if (movieFileCount > 0) {
    stateIcon = icons.EPISODE_FILE;
    stateLabel = translate('Files');
  }

  return (
    <Component className={className} {...otherProps}>
      {isSelectMode ? (
        <MonitorToggleButton
          className={styles.statusIcon}
          monitored={monitored}
          isSaving={isSettingMovieMonitored}
          onPress={onMonitoredPress}
        />
      ) : (
        <StatusIndicator
          className={styles.statusIcon}
          label={monitored ? translate('Monitored') : translate('Unmonitored')}
          title={monitored ? translate('Monitored') : translate('Unmonitored')}
        >
          <Icon name={monitored ? icons.MONITORED : icons.UNMONITORED} />
        </StatusIndicator>
      )}

      <StatusIndicator
        className={styles.statusIcon}
        label={stateLabel}
        title={stateLabel}
      >
        <Icon name={stateIcon} />
      </StatusIndicator>
    </Component>
  );
}

export default MovieStatusCell;
