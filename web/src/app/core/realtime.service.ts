import { Injectable, inject } from '@angular/core';
import { HubConnection, HubConnectionBuilder } from '@microsoft/signalr';
import { AuthService } from './auth.service';
import { NotificationMessage } from './models';

const maxRetryDelayMs = 30_000;

/** A notification is only a hint: after every (re)connect the caller reloads state from the API. */
@Injectable({ providedIn: 'root' })
export class RealtimeService {
  private readonly auth = inject(AuthService);
  private connection: HubConnection | null = null;

  async start(onNotification: (message: NotificationMessage) => void, onResync: () => void): Promise<void> {
    await this.stop();
    this.connection = new HubConnectionBuilder()
      .withUrl('/hubs/events', { accessTokenFactory: () => this.auth.session()?.accessToken ?? '' })
      // The default policy gives up after four attempts; this one keeps trying.
      .withAutomaticReconnect({
        nextRetryDelayInMilliseconds: (context) =>
          Math.min(1000 * 2 ** context.previousRetryCount, maxRetryDelayMs),
      })
      .build();
    this.connection.on('notification', onNotification);
    this.connection.onreconnected(() => onResync());
    await this.connection.start();
    onResync();
  }

  async stop(): Promise<void> {
    await this.connection?.stop();
    this.connection = null;
  }
}
