export type OptimizationManager = 'series' | 'movie';

const BASE_KEY = 'mediaVision.optimize.minimumSaving.';
export const DEFAULT_MINIMUM_SAVINGS_PERCENT = 0;

export function normalizeMinimumSavingsPercent(value: number): number {
  return Number.isFinite(value) &&
    Number.isInteger(value) &&
    value >= 0 &&
    value <= 90
    ? value
    : DEFAULT_MINIMUM_SAVINGS_PERCENT;
}

export function getMinimumSavingsPercent(manager: OptimizationManager) {
  try {
    const value = window.localStorage.getItem(BASE_KEY + manager);

    if (value == null) {
      return DEFAULT_MINIMUM_SAVINGS_PERCENT;
    }

    return normalizeMinimumSavingsPercent(Number(value));
  } catch {
    return DEFAULT_MINIMUM_SAVINGS_PERCENT;
  }
}

export function saveMinimumSavingsPercent(
  manager: OptimizationManager,
  percent: number
) {
  const normalized = normalizeMinimumSavingsPercent(percent);

  try {
    window.localStorage.setItem(BASE_KEY + manager, String(normalized));
  } catch {
    // The command still uses the selected percentage for this session.
  }

  return normalized;
}
