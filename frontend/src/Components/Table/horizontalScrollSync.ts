/**
 * Keep a footer scrollbar and a table synchronized even when they have
 * different viewport widths and therefore different maximum offsets.
 */
export function mapHorizontalScrollPosition(
  offset: number,
  sourceMax: number,
  destinationMax: number
) {
  if (
    !Number.isFinite(offset) ||
    !Number.isFinite(sourceMax) ||
    !Number.isFinite(destinationMax) ||
    sourceMax <= 0 ||
    destinationMax <= 0
  ) {
    return 0;
  }

  return Math.max(
    0,
    Math.min(destinationMax, (offset / sourceMax) * destinationMax)
  );
}
