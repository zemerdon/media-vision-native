/**
 * Reclaim unused horizontal space in Library Import without changing
 * row height. Keep compact control columns at their requested widths,
 * and give extra viewport width to Folder and Match only.
 *
 * Users may still resize individual columns; narrow viewports retain
 * horizontal scrolling instead of squeezing controls to nothing.
 */
export function fitLibraryImportColumns(
  preferred: Readonly<Record<string, number>>,
  availableWidth: number
): Record<string, number> {
  const result = { ...preferred };
  const currentTotal = Object.values(preferred).reduce(
    (sum, width) => sum + width,
    0
  );

  if (
    !Number.isFinite(availableWidth) ||
    availableWidth <= currentTotal ||
    !Number.isFinite(preferred.folder) ||
    !Number.isFinite(preferred.match)
  ) {
    return result;
  }

  const spare = Math.floor(availableWidth - currentTotal);
  const folderExtra = Math.floor(spare * 0.4);
  result.folder += folderExtra;
  result.match += spare - folderExtra;
  return result;
}
