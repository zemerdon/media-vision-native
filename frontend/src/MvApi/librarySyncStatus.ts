/* Manager-aware sync status. Do not acknowledge an unrequested manager. */
type RecordObject = Record<string, unknown>;
type Manager = 'series' | 'movie';
const asRecord = (value: unknown): RecordObject =>
  value !== null && typeof value === 'object' && !Array.isArray(value)
    ? (value as RecordObject)
    : {};

const number = (value: unknown) => {
  const result = Number(value ?? 0);
  return Number.isFinite(result) && result >= 0 ? result : 0;
};

export function describeLatestArtworkSync(data: RecordObject): {
  headline: string;
  pending: boolean;
  outcome: string;
} {
  const latest = number(data.requestId);

  if (latest === 0) {
    return {
      headline: 'No sync request on record',
      pending: false,
      outcome: 'none',
    };
  }

  const requested = asRecord(data.requested);
  const completed = asRecord(data.completed);
  const progress = asRecord(data.progress);
  const selected = (['series', 'movie'] as const).filter(
    (manager) => number(requested[manager] ?? latest) === latest
  );

  if (!selected.length) {
    return {
      headline: `Request #${latest} · Awaiting manager status`,
      pending: true,
      outcome: 'waiting',
    };
  }

  const labels: Record<Manager, string> = {
    series: 'Series + Seasons',
    movie: 'Movies',
  };
  const outcomes = selected.map((manager) => {
    const target = number(requested[manager] ?? latest);
    const acknowledgment = number(completed[manager]);
    const current = asRecord(progress[manager]);

    if (number(current.requestId) === target) {
      if (current.state === 'failed') return 'failed';
      if (current.state === 'cancelled') return 'cancelled';
      if (current.state === 'stopping') return 'stopping';
    }

    return acknowledgment >= target ? 'completed' : 'waiting';
  });
  let outcome = 'waiting';

  if (outcomes.includes('failed')) {
    outcome = 'failed';
  } else if (outcomes.includes('cancelled')) {
    outcome = 'cancelled';
  } else if (outcomes.includes('stopping')) {
    outcome = 'stopping';
  } else if (outcomes.every((entry) => entry === 'completed')) {
    outcome = 'completed';
  }

  const text: Record<string, string> = {
    failed: 'failed',
    cancelled: 'cancelled',
    stopping: 'stopping safely',
    completed: 'completed',
    waiting: 'awaiting requested snapshots',
  };
  return {
    headline: `Request #${latest} · ${selected
      .map((manager) => labels[manager])
      .join(' and ')} · ${text[outcome]}`,
    pending: outcome === 'stopping' || outcome === 'waiting',
    outcome,
  };
}
