import Series from 'Series/Series';
import {
  getSeriesExternalIdentityKeys,
  getSeriesIdentityKey,
} from 'Series/useExistingSeries';

export interface SelectionSnapshot {
  candidate?: Series;
  disabled: boolean;
}

interface SelectionItem {
  id: string;
  selectedSeries?: Series;
  retainedSelection?: boolean;
}

export interface SelectionUpdate {
  id: string;
  isSelected: boolean;
  isDisabled: boolean;
}

// The matcher runs outside the virtualised table. Keep selection in sync
// with *every* folder, not just rows currently mounted by react-window.
// An unchanged selection has no update, so manual checkbox deselection
// cannot be undone by unrelated lookup progress or row scrolling.
export function reconcileImportSeriesSelections(
  previousSelections: ReadonlyMap<string, SelectionSnapshot>,
  allItems: readonly SelectionItem[],
  folderIds: ReadonlySet<string>,
  existingIdentityKeys: ReadonlySet<string>
) {
  const next = new Map<string, SelectionSnapshot>();
  const updates: SelectionUpdate[] = [];

  for (const item of allItems) {
    if (folderIds.has(item.id)) {
      const candidate = item.selectedSeries;
      const identityKey = candidate && getSeriesIdentityKey(candidate);
      const disabled =
        !candidate ||
        !identityKey ||
        getSeriesExternalIdentityKeys(candidate).some((key) =>
          existingIdentityKeys.has(key)
        );
      const previous = previousSelections.get(item.id);

      if (
        !previous ||
        (previous.candidate && getSeriesIdentityKey(previous.candidate)) !==
          identityKey ||
        previous.disabled !== disabled
      ) {
        updates.push({
          id: item.id,
          isSelected:
            !disabled &&
            (previous !== undefined || item.retainedSelection !== false),
          isDisabled: disabled,
        });
      }

      next.set(item.id, { candidate, disabled });
    }
  }

  return { next, updates };
}
