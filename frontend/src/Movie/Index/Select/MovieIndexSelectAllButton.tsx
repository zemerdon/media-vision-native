import React, { useCallback } from 'react';
import { useSelect } from 'App/Select/SelectContext';
import PageToolbarButton, {
  PageToolbarButtonProps,
} from 'Components/Page/Toolbar/PageToolbarButton';
import { icons } from 'Helpers/Props';
import translate from 'Utilities/String/translate';

interface Props extends Omit<PageToolbarButtonProps, 'iconName'> {
  isSelectMode: boolean;
}

function MovieIndexSelectAllButton({ isSelectMode, overflowComponent }: Props) {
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
    <PageToolbarButton
      label={allSelected ? translate('UnselectAll') : translate('SelectAll')}
      iconName={iconName}
      overflowComponent={overflowComponent}
      onPress={onPress}
    />
  ) : null;
}

export default MovieIndexSelectAllButton;
