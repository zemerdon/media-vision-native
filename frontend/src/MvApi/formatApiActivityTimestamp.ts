import moment from 'moment-timezone';
import formatDateTime from 'Utilities/Date/formatDateTime';

/**
 * API timestamps are canonical UTC in transport. Render them in the viewer's
 * configured Core UI timezone/date/time format, without altering their value.
 */
export default function formatApiActivityTimestamp(
  timestamp: unknown,
  dateFormat = 'DD/MM/YYYY',
  timeFormat = 'h(:mm)a'
) {
  if (typeof timestamp !== 'string' || !timestamp.trim()) {
    return '—';
  }

  const date = moment(timestamp, moment.ISO_8601, true);

  if (!date.isValid()) {
    return '—';
  }

  return formatDateTime(date, dateFormat, timeFormat);
}
