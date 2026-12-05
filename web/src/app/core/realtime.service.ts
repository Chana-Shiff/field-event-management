import { Injectable, inject, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder } from '@microsoft/signalr';
import { AuthService } from './auth.service';
import { NotificationMessage } from './models';

export type ConnectionState = 'connecting' | 'connected' | 'reconnecting';

// Low enough that the screen is live again soon after a server restart; high enough for a small team.
const maxRetryDelayMs = 15_000;
const retryDelayMs = (attempt: number) => Math.min(1000 * 2 ** attempt, maxRetryDelayMs);

/** A notification is only a hint: after every (re)connect the caller reloads state from the API. */
@Injectable({ providedIn: 'root' })
export class RealtimeService {
  private readonly auth = inject(AuthService);
  private connection: HubConnection | null = null;
  private retryTimer: ReturnType<typeof setTimeout> | undefined;

  readonly state = signal<ConnectionState>('connecting');

  start(onNotification: (message: NotificationMessage) => void, onResync: () => void): void {
    this.stop();
    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/events', { accessTokenFactory: () => this.auth.session()?.accessToken ?? '' })
      // The default policy gives up after four attempts; this one keeps trying.
      .withAutomaticReconnect({
        nextRetryDelayInMilliseconds: (context) => retryDelayMs(context.previousRetryCount),
      })
      .build();
    this.connection = connection;
    this.state.set('connecting');

    connection.on('notification', onNotification);
    connection.onreconnecting(() => this.state.set('reconnecting'));
    connection.onreconnected(() => {
      this.state.set('connected');
      onResync();
    });
    // The server may close the connection and forbid an automatic reconnect.
    connection.onclose(() => {
      if (this.connection === connection) {
        this.state.set('reconnecting');
        this.retryLater(connection, onResync, 0);
      }
    });

    void this.connect(connection, onResync, 0);
  }

  stop(): void {
    clearTimeout(this.retryTimer);
    const connection = this.connection;
    this.connection = null;
    void connection?.stop();
  }

  /** Automatic reconnect does not cover the first connection, so it is retried here. */
  private async connect(connection: HubConnection, onResync: () => void, attempt: number): Promise<void> {
    if (this.connection !== connection) {
      return;
    }

    try {
      await connection.start();
    } catch {
      if (this.connection === connection) {
        this.state.set('reconnecting');
        this.retryLater(connection, onResync, attempt);
      }

      return;
    }

    if (this.connection !== connection) {
      await connection.stop();
      return;
    }

    this.state.set('connected');
    onResync();
  }

  private retryLater(connection: HubConnection, onResync: () => void, attempt: number): void {
    clearTimeout(this.retryTimer);
    this.retryTimer = setTimeout(() => void this.connect(connection, onResync, attempt + 1), retryDelayMs(attempt));
  }
}
