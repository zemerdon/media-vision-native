/**
 * Presentation-only root folder order, independent for Series and Movies.
 * Never persists or modifies operational root folder records or IDs.
 */
const PREFIX = 'mediaVision.rootFolderDisplayOrder.';

export function readRootFolderDisplayOrder(
  manager: 'series' | 'movies'
): number[] {
  try {
    const saved = JSON.parse(
      window.localStorage.getItem(PREFIX + manager) ?? '[]'
    );

    if (!Array.isArray(saved)) {
      return [];
    }

    return saved.filter(
      (id, index) =>
        Number.isSafeInteger(id) && id > 0 && saved.indexOf(id) === index
    );
  } catch {
    return [];
  }
}

export function saveRootFolderDisplayOrder(
  manager: 'series' | 'movies',
  order: readonly number[]
) {
  try {
    window.localStorage.setItem(PREFIX + manager, JSON.stringify(order));
  } catch {
    // Storage may be disabled. Drag ordering still works for this page visit.
  }
}

export function arrangeRootFolders<T extends { id: number }>(
  folders: readonly T[],
  preferredOrder: readonly number[]
): T[] {
  const positions = new Map(preferredOrder.map((id, index) => [id, index]));
  return [...folders].sort((left, right) => {
    const leftPos = positions.get(left.id) ?? Number.MAX_SAFE_INTEGER;
    const rightPos = positions.get(right.id) ?? Number.MAX_SAFE_INTEGER;
    return leftPos - rightPos;
  });
}

export function moveRootFolder(
  currentIds: readonly number[],
  fromId: number,
  toId: number
): number[] {
  const result = [...currentIds];
  const from = result.indexOf(fromId);
  const to = result.indexOf(toId);

  if (from < 0 || to < 0 || from === to) {
    return result;
  }

  result.splice(from, 1);
  result.splice(to, 0, fromId);
  return result;
}
