import fetchJson, { urlBase } from 'Utilities/Fetch/fetchJson';

export interface MvApiConnection {
  adminUrl: string;
  configured: boolean;
  passwordless: boolean;
}

export interface MvApiStatus {
  configured: boolean;
  connected: boolean;
  message: string;
}

export type JsonRecord = Record<string, unknown>;

const headers = () => ({ 'X-Api-Key': window.MediaVision.apiKey });
const root = `${urlBase}/api/v3/mvapi`;

export function asObject(value: unknown): JsonRecord {
  return value && typeof value === 'object' && !Array.isArray(value)
    ? (value as JsonRecord)
    : {};
}

export function asObjects(value: unknown): JsonRecord[] {
  return Array.isArray(value) ? value.map(asObject) : [];
}

export function display(value: unknown): string {
  return value === null || value === undefined || value === ''
    ? '—'
    : String(value);
}

export function bytes(value: unknown): string {
  // Missing measurements are unknown, not zero-byte files.
  if (value === null || value === undefined || value === '') {
    return 'Unavailable';
  }

  const n = Number(value);
  if (!Number.isFinite(n) || n < 0) return 'Unavailable';
  if (n < 1024) return `${n} B`;
  if (n < 1024 * 1024) return `${(n / 1024).toFixed(1)} KiB`;
  if (n < 1024 * 1024 * 1024) return `${(n / 1024 / 1024).toFixed(1)} MiB`;
  return `${(n / 1024 / 1024 / 1024).toFixed(2)} GiB`;
}

export function getConnection(): Promise<MvApiConnection> {
  return fetchJson({ path: `${root}/connection`, headers: headers() });
}

export function saveConnection(adminUrl: string): Promise<MvApiConnection> {
  return fetchJson({
    path: `${root}/connection`,
    method: 'PUT',
    headers: headers(),
    body: { adminUrl },
  });
}

// Tests an unsaved candidate origin through the authorized Core server gateway.
export function testConnection(
  adminUrl: string
): Promise<{ connected: boolean; message: string }> {
  return fetchJson({
    path: `${root}/connection/test`,
    method: 'POST',
    headers: headers(),
    body: { adminUrl },
    timeout: 35000,
  });
}

export function getStatus(): Promise<MvApiStatus> {
  return fetchJson({
    path: `${root}/status`,
    headers: headers(),
    timeout: 6000,
  });
}

// Path is a fixed, application-owned operation, never a user-provided remote URL.
export function apiGet(path: string): Promise<JsonRecord> {
  return fetchJson({
    path: `${root}/data/${path}`,
    headers: headers(),
    timeout: 35000,
  });
}

export function apiPost(
  path: string,
  body: JsonRecord = {}
): Promise<JsonRecord> {
  return fetchJson({
    path: `${root}/data/${path}`,
    method: 'POST',
    headers: headers(),
    body,
    timeout: 35000,
  });
}
