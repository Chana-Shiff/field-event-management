import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom, timeout } from 'rxjs';
import { EventsApiService } from '../../core/events-api.service';
import { EventSummary, NotificationMessage } from '../../core/models';
import { RealtimeService } from '../../core/realtime.service';
import { byOccurredAtDescending } from './event-list';

const tickMs = 15_000;
const staleAfterMs = 60_000;
const requestTimeoutMs = 10_000;

/**
 * The state of the dispatcher screen. The API is the only source of the list; SignalR only says when to
 * reload it, so a lost, repeated or reordered notification cannot corrupt what is shown.
 */
@Injectable()
export class DispatcherEventsStore {
  private readonly api = inject(EventsApiService);
  private readonly realtime = inject(RealtimeService);

  private readonly all = signal<EventSummary[]>([]);
  private readonly unseenIds = signal<ReadonlySet<string>>(new Set());
  private loading = false;
  private reloadRequested = false;
  private lastSuccess = 0;
  private destroyed = false;
  private timer: ReturnType<typeof setInterval> | undefined;

  readonly events = this.all.asReadonly();
  readonly loaded = signal(false);
  readonly loadFailed = signal(false);
  readonly lastSyncAt = signal<Date | null>(null);
  readonly connection = this.realtime.state;
  /** Events that appeared while the screen was open and were not acknowledged yet. */
  readonly unseen = computed(() => this.all().filter((event) => this.unseenIds().has(event.id)));

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      clearInterval(this.timer);
      this.realtime.stop();
    });
  }

  start(): void {
    void this.refresh();
    this.realtime.start(
      (message) => this.onNotification(message),
      () => void this.refresh(),
    );
    // Safety net: poll while the live channel is down or the last load failed, and once a minute
    // anyway, because the server does not retry a notification it failed to send.
    this.timer = setInterval(() => {
      if (this.connection() !== 'connected' || this.loadFailed() || Date.now() - this.lastSuccess >= staleAfterMs) {
        void this.refresh();
      }
    }, tickMs);
  }

  /** One request at a time. Calls during a request are merged into one more request after it. */
  async refresh(): Promise<void> {
    if (this.loading) {
      this.reloadRequested = true;
      return;
    }

    this.loading = true;
    do {
      this.reloadRequested = false;
      try {
        const events = await firstValueFrom(this.api.list().pipe(timeout(requestTimeoutMs)));
        if (!this.destroyed) {
          this.apply(events);
        }
      } catch {
        // The last good list stays on screen; the template says that it may be out of date.
        this.loadFailed.set(true);
      }
    } while (this.reloadRequested && !this.destroyed);
    this.loading = false;
  }

  isUnseen(id: string): boolean {
    return this.unseenIds().has(id);
  }

  acknowledge(id?: string): void {
    this.unseenIds.update((ids) => new Set(id ? [...ids].filter((other) => other !== id) : []));
  }

  private onNotification(message: NotificationMessage): void {
    if (message.type === 'eventCreated' && message.eventId) {
      this.markUnseen([message.eventId]);
    }

    void this.refresh();
  }

  private apply(events: EventSummary[]): void {
    // Compared with the previous list, so events that arrived during a disconnection are marked too.
    if (this.loaded()) {
      const known = new Set(this.all().map((event) => event.id));
      this.markUnseen(events.filter((event) => !known.has(event.id)).map((event) => event.id));
    }

    this.all.set([...events].sort(byOccurredAtDescending));
    this.loaded.set(true);
    this.loadFailed.set(false);
    this.lastSuccess = Date.now();
    this.lastSyncAt.set(new Date());
  }

  private markUnseen(added: string[]): void {
    if (added.length > 0) {
      this.unseenIds.update((ids) => new Set([...ids, ...added]));
    }
  }
}
