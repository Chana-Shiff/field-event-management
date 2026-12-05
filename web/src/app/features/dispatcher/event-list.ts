import { EventPriority, EventStatus, EventSummary } from '../../core/models';

export const statusLabels: Record<EventStatus, string> = {
  New: 'חדש',
  Assigned: 'מוקצה',
  InProgress: 'בטיפול',
  OnHold: 'בהמתנה',
  Closed: 'סגור',
  Cancelled: 'מבוטל',
};

export const priorityLabels: Record<EventPriority, string> = {
  Low: 'נמוכה',
  Normal: 'רגילה',
  High: 'גבוהה',
  Critical: 'קריטית',
};

const lateAfterMs = 2 * 60_000;

export const isActive = (event: EventSummary) => event.status !== 'Closed' && event.status !== 'Cancelled';

/** An event that reached the server well after it happened, typically after an outage. */
export const isLate = (event: EventSummary) =>
  Date.parse(event.receivedAt) - Date.parse(event.occurredAt) > lateAfterMs;

/**
 * Newest first by the time the event happened (ADR-04): delivery order is not guaranteed.
 * Sorting here is enough while the API returns the whole list; paging would move it to the query.
 */
export const byOccurredAtDescending = (a: EventSummary, b: EventSummary) =>
  Date.parse(b.occurredAt) - Date.parse(a.occurredAt) || Date.parse(b.receivedAt) - Date.parse(a.receivedAt);
