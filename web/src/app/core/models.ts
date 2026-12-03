export type UserRole = 'Dispatcher' | 'Technician';
export type EventStatus = 'New' | 'Assigned' | 'InProgress' | 'OnHold' | 'Closed' | 'Cancelled';
export type EventPriority = 'Low' | 'Normal' | 'High' | 'Critical';

export interface LoginResponse {
  accessToken: string;
  expiresAt: string;
  displayName: string;
  role: UserRole;
}

export interface EventSummary {
  id: string;
  title: string;
  priority: EventPriority;
  status: EventStatus;
  location: string | null;
  assignedTechnicianId: string | null;
  occurredAt: string;
  receivedAt: string;
}

export interface NotificationMessage {
  type: string;
  eventId: string | null;
  title: string;
  body: string;
  url: string;
}
