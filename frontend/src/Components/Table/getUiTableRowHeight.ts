export type UiDisplayDensity = 'comfortable' | 'compact' | 'ultraCompact';

/**
 * The rendered height and react-window's measured height must agree.
 * Artwork rows retain their full 70px preview; text-only rows are denser.
 */
export default function getUiTableRowHeight(
  density: UiDisplayDensity | undefined,
  showArtwork: boolean,
  isSmallScreen: boolean,
  fontSize: 'small' | 'normal' | 'large' | undefined = 'normal'
): number {
  if (showArtwork) {
    return 70;
  }

  if (isSmallScreen) {
    return 38; // preserve tap targets even in Ultra Compact mode
  }

  if (density === 'ultraCompact') {
    return fontSize === 'large' ? 33 : 28;
  }

  if (density === 'compact') {
    return fontSize === 'large' ? 36 : 33;
  }

  return 38;
}
