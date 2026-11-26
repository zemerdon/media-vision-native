import { useEffect, useMemo, useRef } from 'react';
import { useSelect } from 'App/Select/SelectContext';
import { getSeriesExternalIdentityKeys } from 'Series/useExistingSeries';
import useSeries from 'Series/useSeries';
import { ImportSeriesItem, useImportSeriesItems } from './importSeriesStore';
import {
  reconcileImportSeriesSelections,
  SelectionSnapshot,
} from './reconcileImportSeriesSelections';

interface ImportSeriesSelectionControllerProps {
  folderIds: ReadonlySet<string>;
}

// The import matcher runs outside react-window's visible rows. Selection
// must follow *all* matching outcomes, including rows never scrolled into
// view. Only identity/eligibility changes reset a checkbox; a user's manual
// deselection is otherwise preserved.
export default function ImportSeriesSelectionController({
  folderIds,
}: ImportSeriesSelectionControllerProps) {
  const allItems = useImportSeriesItems();
  const { data: existingSeries = [] } = useSeries();
  const { synchronizeSelections } = useSelect<ImportSeriesItem>();
  const previousSelections = useRef(new Map<string, SelectionSnapshot>());

  const existingIdentityKeys = useMemo(
    () =>
      new Set(
        existingSeries
          .flatMap(getSeriesExternalIdentityKeys)
          .filter((key): key is string => !!key)
      ),
    [existingSeries]
  );

  useEffect(() => {
    const { next, updates } = reconcileImportSeriesSelections(
      previousSelections.current,
      allItems,
      folderIds,
      existingIdentityKeys
    );

    previousSelections.current = next;
    synchronizeSelections(updates);
  }, [allItems, existingIdentityKeys, folderIds, synchronizeSelections]);

  return null;
}
