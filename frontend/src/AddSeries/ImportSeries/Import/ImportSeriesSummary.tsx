import React from 'react';
import { useSelect } from 'App/Select/SelectContext';
import LibraryImportSummary from 'Components/Table/LibraryImportSummary';
import { ImportSeriesItem, useImportSeriesItems } from './importSeriesStore';

interface ImportSeriesSummaryProps {
  folderCount: number;
}

function ImportSeriesSummary({ folderCount }: ImportSeriesSummaryProps) {
  const items = useImportSeriesItems();
  const { selectedCount } = useSelect<ImportSeriesItem>();
  const matched = items.filter((item) => !!item.selectedSeries).length;
  const searched = items.filter((item) => item.hasSearched).length;

  return (
    <LibraryImportSummary
      total={folderCount}
      matched={matched}
      searched={searched}
      selected={selectedCount}
      review={
        items.filter(
          (item) =>
            item.hasSearched &&
            !item.selectedSeries &&
            !item.lookupError &&
            item.lookupDecisionStatus !== 'unmatched'
        ).length
      }
      failed={items.filter((item) => Boolean(item.lookupError)).length}
      unmatched={
        items.filter(
          (item) =>
            item.hasSearched &&
            !item.selectedSeries &&
            item.lookupDecisionStatus === 'unmatched'
        ).length
      }
    />
  );
}

export default ImportSeriesSummary;
