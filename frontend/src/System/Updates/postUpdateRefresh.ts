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

    // A long-running backup can exceed ten minutes. The server journal
    // determines whether an operation has ended, not a browser timeout.
    if (
      typeof pending.previousVersion !== 'string' ||
      typeof pending.startedAt !== 'number' ||
      !Number.isFinite(pending.startedAt)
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
    window.dispatchEvent(new Event(CORE_UPDATE_STARTED_EVENT));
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
