import formatBytes from './formatBytes';

// History events may predate size capture. Never infer zero bytes from absence.
export function historySizeBytes(data: unknown): number | null {
  const record =
    data && typeof data === 'object' && !Array.isArray(data)
      ? (data as Record<string, unknown>)
      : {};
  const value = record.size ?? record.Size ?? record.OptimizationImportedSize;
  if (value === null || value === undefined || value === '') return null;
  const number = Number(value);
  if (!Number.isSafeInteger(number) || number < 0) return null;
  return number;
}

export function historySizeLabel(data: unknown): string {
  const size = historySizeBytes(data);
  return size === null ? '—' : formatBytes(size);
}
