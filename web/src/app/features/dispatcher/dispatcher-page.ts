import { DatePipe } from '@angular/common';
import { Component, OnInit, afterRenderEffect, computed, inject, input, signal } from '@angular/core';
import { DispatcherEventsStore } from './dispatcher-events.store';
import { isActive, isLate, priorityLabels, statusLabels } from './event-list';

@Component({
  selector: 'app-dispatcher-page',
  imports: [DatePipe],
  providers: [DispatcherEventsStore],
  templateUrl: './dispatcher-page.html',
  styleUrl: './dispatcher-page.css',
})
export class DispatcherPage implements OnInit {
  readonly store = inject(DispatcherEventsStore);

  /** Query parameter of a notification link: /dispatcher?eventId=... */
  readonly eventId = input<string>();

  readonly showFinished = signal(false);
  readonly visible = computed(() =>
    this.store.events().filter((event) => this.showFinished() || isActive(event) || event.id === this.eventId()),
  );
  readonly activeCount = computed(() => this.store.events().filter(isActive).length);

  readonly statusLabels = statusLabels;
  readonly priorityLabels = priorityLabels;
  readonly isLate = isLate;

  private scrolledTo: string | undefined;

  constructor() {
    // Once per link, as soon as its row exists.
    afterRenderEffect(() => {
      const id = this.eventId();
      if (id && id !== this.scrolledTo && this.visible().some((event) => event.id === id)) {
        this.scrolledTo = id;
        this.reveal(id);
      }
    });
  }

  ngOnInit(): void {
    this.store.start();
  }

  /** Scrolls to the row and flashes it: on a short list there is nothing to scroll, and the click must still show. */
  reveal(id: string): void {
    const row = document.getElementById(`event-${id}`);
    row?.scrollIntoView({ block: 'center', behavior: 'smooth' });
    row?.animate(
      [{ backgroundColor: '#ffd23f' }, { backgroundColor: '#ffd23f', offset: 0.6 }, { backgroundColor: 'transparent' }],
      { duration: 2000 },
    );
  }
}
