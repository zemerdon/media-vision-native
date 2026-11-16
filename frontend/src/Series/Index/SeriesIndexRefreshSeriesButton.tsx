import React, { useCallback } from 'react';
import { useSelect } from 'App/Select/SelectContext';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting, useExecuteCommand } from 'Commands/useCommands';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import { icons } from 'Helpers/Props';
import Series from 'Series/Series';
import { useSeriesIndex } from 'Series/useSeries';
import translate from 'Utilities/String/translate';

interface SeriesIndexRefreshSeriesButtonProps {
  isSelectMode: boolean;
  selectedFilterKey: string | number;
}

function SeriesIndexRefreshSeriesButton(
  props: SeriesIndexRefreshSeriesButtonProps
) {
  const isRefreshing = useCommandExecuting(CommandNames.RefreshSeries);
  const { data, totalItems } = useSeriesIndex();

  const executeCommand = useExecuteCommand();
  const { isSelectMode, selectedFilterKey } = props;
  const { anySelected, getSelectedIds } = useSelect<Series>();

  let refreshLabel = translate('UpdateAll');

  if (anySelected) {
    refreshLabel = translate('UpdateSelected');
  } else if (selectedFilterKey !== 'all') {
    refreshLabel = translate('UpdateFiltered');
  }

  const onPress = useCallback(() => {
    const isSelected = isSelectMode && anySelected;
    const isAll = !isSelected && selectedFilterKey === 'all';

    // An explicit empty ID list invokes the existing Series-only bulk path,
    // which emits one actionable identity-conflict summary instead of hundreds
    // of per-Series warnings. Filtered/selected stay strictly scoped.
    const seriesToRefresh = isAll
      ? []
      : isSelected ? getSelectedIds() : data.map((series) => series.id);

    if (!isAll && seriesToRefresh.length === 0) {
      return;
    }

    executeCommand({
      name: CommandNames.RefreshSeries,
      seriesIds: seriesToRefresh,
    });
  }, [
    executeCommand,
    anySelected,
    isSelectMode,
    selectedFilterKey,
    data,
    getSelectedIds,
  ]);

  return (
    <PageToolbarButton
      label={refreshLabel}
      isSpinning={isRefreshing}
      isDisabled={!totalItems}
      iconName={icons.REFRESH}
      onPress={onPress}
    />
  );
}

export default SeriesIndexRefreshSeriesButton;
