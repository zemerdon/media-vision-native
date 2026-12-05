import React, { SyntheticEvent, useCallback } from 'react';
import { useSelect } from 'App/Select/SelectContext';
import Icon from 'Components/Icon';
import Link from 'Components/Link/Link';
import { icons } from 'Helpers/Props';
import styles from './SeriesIndexPosterSelect.css';

interface SeriesIndexPosterSelectProps {
  seriesId: number;
  titleSlug: string;
}

function SeriesIndexPosterSelect({
  seriesId,
  titleSlug,
}: SeriesIndexPosterSelectProps) {
  const { toggleSelected, useIsSelected } = useSelect();
  const isSelected = useIsSelected(seriesId);

  const onSelectPress = useCallback(
    (event: SyntheticEvent<HTMLElement, PointerEvent>) => {
      if (event.nativeEvent.ctrlKey || event.nativeEvent.metaKey) {
        window.open(
          `${window.MediaVision.urlBase}/series/${titleSlug}`,
          '_blank'
        );
        return;
      }

      const shiftKey = event.nativeEvent.shiftKey;

      toggleSelected({
        id: seriesId,
        isSelected: !isSelected,
        shiftKey,
      });
    },
    [seriesId, titleSlug, isSelected, toggleSelected]
  );

  return (
    <Link className={styles.checkButton} onPress={onSelectPress}>
      <span
        className={`${styles.checkContainer} ${
          isSelected ? styles.selected : styles.unselected
        }`}
        aria-hidden="true"
      >
        {isSelected ? <Icon name={icons.CHECK} size={12} /> : null}
      </span>
    </Link>
  );
}

export default SeriesIndexPosterSelect;
