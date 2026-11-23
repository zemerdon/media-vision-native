import React, { useCallback } from 'react';
import { useSelect } from 'App/Select/SelectContext';
import PageToolbarOverflowMenuItem from 'Components/Page/Toolbar/PageToolbarOverflowMenuItem';
import { icons } from 'Helpers/Props';
import translate from 'Utilities/String/translate';

interface Props {
  isSelectMode: boolean;
}

function MovieIndexSelectAllMenuItem({ isSelectMode }: Props) {
  const { allSelected, allUnselected, selectAll, unselectAll } = useSelect();

  let iconName = icons.SQUARE_MINUS;

  if (allSelected) {
    iconName = icons.CHECK_SQUARE;
  } else if (allUnselected) {
    iconName = icons.SQUARE;
  }

  const onPress = useCallback(() => {
    if (allSelected) {
      unselectAll();
    } else {
      selectAll();
    }
  }, [allSelected, selectAll, unselectAll]);

  return isSelectMode ? (
    <PageToolbarOverflowMenuItem
      label={allSelected ? translate('UnselectAll') : translate('SelectAll')}
      iconName={iconName}
      onPress={onPress}
    />
  ) : null;
}

export default MovieIndexSelectAllMenuItem;
