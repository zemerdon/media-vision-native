import copy from 'copy-to-clipboard';

export type CopyResult = 'copied' | 'selected' | 'failed';

/**
 * Native clipboard permission is often unavailable on LAN HTTP.
 * Fallback to the existing synchronous clipboard utility, then select a
 * visible value for manual copying when the caller supplies one.
 */
export async function copyTextWithFallback(
  value: string,
  selectTarget?: HTMLElement | null
): Promise<CopyResult> {
  if (!value) return 'failed';

  try {
    if (window.isSecureContext && navigator.clipboard?.writeText) {
      await navigator.clipboard.writeText(value);
      return 'copied';
    }
  } catch {
    // LAN, clipboard permission denied or browser restriction: use fallback.
  }

  try {
    if (copy(value)) return 'copied';
  } catch {
    // Restricted browser: allow manual copying from visible text.
  }

  if (!selectTarget) return 'failed';

  try {
    const selection = window.getSelection();
    if (!selection) return 'failed';
    const range = document.createRange();
    range.selectNodeContents(selectTarget);
    selection.removeAllRanges();
    selection.addRange(range);
    return 'selected';
  } catch {
    return 'failed';
  }
}
