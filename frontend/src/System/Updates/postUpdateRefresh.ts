/** Persist only nonsecret version hints; installed truth comes from system/status. */
const CORE_UPDATE_KEY = 'mv-core-update-pending';
export const CORE_UPDATE_STARTED_EVENT = 'mv-core-update-started';

interface PendingCoreUpdate {
  previousVersion: string;
  startedAt: number;
}

export function markCoreUpdatePending(previousVersion: string): void {
  try {
    const pending: PendingCoreUpdate = {
      previousVersion,
      startedAt: Date.now(),
    };
    sessionStorage.setItem(CORE_UPDATE_KEY, JSON.stringify(pending));
    window.dispatchEvent(new Event(CORE_UPDATE_STARTED_EVENT));
  } catch {
    // Some privacy modes restrict session storage; the SignalR version
    // notification still triggers the same installed-version verification.
  }
}

export function readCoreUpdatePending(): PendingCoreUpdate | null {
  try {
    const raw = sessionStorage.getItem(CORE_UPDATE_KEY);
    if (!raw) return null;

    const pending = JSON.parse(raw) as PendingCoreUpdate;

    // Stop polling after ten minutes if an install failed or was abandoned.
    if (
      typeof pending.previousVersion !== 'string' ||
      typeof pending.startedAt !== 'number' ||
      Date.now() - pending.startedAt > 10 * 60 * 1000
    ) {
      sessionStorage.removeItem(CORE_UPDATE_KEY);
      return null;
    }

    return pending;
  } catch {
    return null;
  }
}

export function clearCoreUpdatePending(): void {
  try {
    sessionStorage.removeItem(CORE_UPDATE_KEY);
  } catch {
    // Nonessential storage cleanup.
  }
}

export function verifiedUpdateReloadUrl(installedVersion: string): string {
  const url = new URL(window.location.href);
  // Force a fresh app HTML/Webpack bundle, preserving the hash route and
  // user density settings, even when the browser cached the old document.
  url.searchParams.set('_mv_ui', `${installedVersion}-${Date.now()}`);
  return url.toString();
}
