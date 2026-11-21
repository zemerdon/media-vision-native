import type { OptimizationManager } from './optimizationPercent';

export interface OptimizeCommandScope {
  all?: boolean;
  movieIds?: number[];
  seriesIds?: number[];
  minimumSavingsPercent?: number;
  previewOnly?: boolean;
}

// A live run must not silently expand a previously previewed selection
// when the operator switches between Selected and All monitored.
export function matchesDryRunScope(
  manager: OptimizationManager,
  body: OptimizeCommandScope | null | undefined,
  all: boolean,
  ids: readonly number[],
  minimumSavingsPercent: number
): boolean {
  if (
    !body?.previewOnly ||
    body.all !== all ||
    body.minimumSavingsPercent !== minimumSavingsPercent
  ) {
    return false;
  }

  if (all) {
    return true;
  }

  const recorded = manager === 'movie' ? body.movieIds : body.seriesIds;
  if (
    !Array.isArray(recorded) ||
    recorded.length === 0 ||
    recorded.length !== ids.length ||
    recorded.some((id) => !Number.isInteger(id) || id <= 0) ||
    ids.some((id) => !Number.isInteger(id) || id <= 0)
  ) {
    return false;
  }

  const currentSet = new Set(ids);
  const previousSet = new Set(recorded);
  return (
    currentSet.size === ids.length &&
    previousSet.size === recorded.length &&
    previousSet.size === currentSet.size &&
    recorded.every((id) => currentSet.has(id))
  );
}
