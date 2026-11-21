// Quality Definition values are MiB per MINUTE, not MiB per hour.
// This mirrors the backend sizing policy (MiB = 1024 * 1024 bytes).
export function runtimeMinutes(hours: number, minutes: number): number {
  if (!Number.isFinite(hours) || !Number.isFinite(minutes)) {
    return 0;
  }

  return Math.max(0, hours * 60 + minutes);
}

export function sizeInMiB(
  mebibytesPerMinute: number | null,
  durationMinutes: number
): number | null {
  if (mebibytesPerMinute == null || mebibytesPerMinute <= 0) {
    return null;
  }

  if (!Number.isFinite(durationMinutes) || durationMinutes <= 0) {
    return null;
  }

  return mebibytesPerMinute * durationMinutes;
}

export function targetMiBPerMinute(
  targetGiB: number,
  durationMinutes: number
): number | null {
  if (!Number.isFinite(targetGiB) || targetGiB <= 0) {
    return null;
  }

  if (!Number.isFinite(durationMinutes) || durationMinutes <= 0) {
    return null;
  }

  return (targetGiB * 1024) / durationMinutes;
}
