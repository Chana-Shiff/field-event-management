import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { EventSummary } from './models';

@Injectable({ providedIn: 'root' })
export class EventsApiService {
  private readonly http = inject(HttpClient);

  list(): Observable<EventSummary[]> {
    return this.http.get<EventSummary[]>('/api/events');
  }
}
