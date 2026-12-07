import React, { SyntheticEvent, useCallback } from 'react';
import { useSelect } from 'App/Select/SelectContext';
import Icon from 'Components/Icon';
import Link from 'Components/Link/Link';
import { icons } from 'Helpers/Props';
import styles from 'Series/Index/Select/SeriesIndexPosterSelect.css';

interface Props {
  movieId: number;
}

function MovieIndexPosterSelect({ movieId }: Props) {
  const { toggleSelected, useIsSelected } = useSelect();
  const isSelected = useIsSelected(movieId);

  const onSelectPress = useCallback(
    (event: SyntheticEvent<HTMLElement, PointerEvent>) => {
      if (event.nativeEvent.ctrlKey || event.nativeEvent.metaKey) {
        window.open(
          `${window.MediaVision.urlBase}/movies/${movieId}`,
          '_blank'
        );
        return;
      }

      toggleSelected({
        id: movieId,
        isSelected: !isSelected,
        shiftKey: event.nativeEvent.shiftKey,
      });
    },
    [isSelected, movieId, toggleSelected]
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

export default MovieIndexPosterSelect;
