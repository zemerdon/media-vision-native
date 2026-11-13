import React from 'react';
import MenuContent from 'Components/Menu/MenuContent';
import SortMenu from 'Components/Menu/SortMenu';
import SortMenuItem from 'Components/Menu/SortMenuItem';
import { align } from 'Helpers/Props';
import { SortDirection } from 'Helpers/Props/sortDirections';
import translate from 'Utilities/String/translate';

interface MovieIndexSortMenuProps {
  sortKey?: string;
  sortDirection?: SortDirection;
  isDisabled: boolean;
  onSortSelect(sortKey: string): void;
}

function MovieIndexSortMenu({
  sortKey,
  sortDirection,
  isDisabled,
  onSortSelect,
}: MovieIndexSortMenuProps) {
  const items = [
    ['status', 'MonitoredStatus'],
    ['sortTitle', 'Title'],
    ['year', 'Year'],
    ['qualityProfileId', 'QualityProfile'],
    ['added', 'Added'],
    ['movieFileCount', 'Files'],
    ['path', 'Path'],
    ['sizeOnDisk', 'SizeOnDisk'],
    ['tags', 'Tags'],
  ] as const;

  return (
    <SortMenu isDisabled={isDisabled} alignMenu={align.RIGHT}>
      <MenuContent>
        {items.map(([name, label]) => (
          <SortMenuItem
            key={name}
            name={name}
            sortKey={sortKey}
            sortDirection={sortDirection}
            onPress={onSortSelect}
          >
            {translate(label)}
          </SortMenuItem>
        ))}
      </MenuContent>
    </SortMenu>
  );
}

export default MovieIndexSortMenu;
