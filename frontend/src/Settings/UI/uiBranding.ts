import { useSyncExternalStore } from 'react';

export const DEFAULT_APP_NAME = 'Media Vision';
export const DEFAULT_POWER_STYLE = 'neonGreen';

export const POWER_ICON_OPTIONS = [
  { key: 'neonBlue', value: 'A — Neon Blue' },
  { key: 'neonGradient', value: 'B — Neon Gradient' },
  { key: 'neonGreen', value: 'C — Neon Green' },
  { key: 'neonAmber', value: 'D — Neon Amber' },
  { key: 'glowingButton', value: 'E — Glowing Button' },
  { key: 'roundedSquare', value: 'F — Rounded Square' },
  { key: 'filledGlow', value: 'G — Filled Glow' },
  { key: 'dualRing', value: 'H — Dual Ring' },
] as const;

export type PowerIconStyle = (typeof POWER_ICON_OPTIONS)[number]['key'];
export interface BrandingPreview {
  name: string;
  icon: PowerIconStyle;
}

let preview: BrandingPreview | null = null;
const listeners = new Set<() => void>();

export function normaliseAppName(name: unknown): string {
  if (typeof name !== 'string') {
    return DEFAULT_APP_NAME;
  }

  // eslint-disable-next-line no-control-regex -- Remove untrusted C0/DEL display characters.
  const cleaned = name.replace(/[\u0000-\u001f\u007f]/g, '').trim();
  return cleaned.slice(0, 48) || DEFAULT_APP_NAME;
}

export function normalisePowerStyle(value: unknown): PowerIconStyle {
  return POWER_ICON_OPTIONS.some((item) => item.key === value)
    ? (value as PowerIconStyle)
    : DEFAULT_POWER_STYLE;
}

export function setBrandingPreview(value: BrandingPreview | null) {
  preview = value;
  listeners.forEach((listener) => listener());
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

function currentPreview() {
  return preview;
}

function getServerPreview() {
  return null;
}

export function useBrandingPreview() {
  return useSyncExternalStore(subscribe, currentPreview, getServerPreview);
}
