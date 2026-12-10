import { Injectable, computed, inject, signal } from '@angular/core';
import { ApiService } from './api.service';
import { CitizenTicketAlert } from './models';
import { ToastService } from './toast.service';

@Injectable({ providedIn: 'root' })
export class TicketAlertsService {
  private static readonly seenKey = 'adliran.ticketSeen';

  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly alerts = signal<CitizenTicketAlert[]>([]);
  readonly seen = signal<Record<string, string>>(this.loadSeen());

  readonly unread = computed(
    () => this.alerts().filter((alert) => this.seen()[alert.ticketId] !== alert.updatedAt).length,
  );

  private timer?: number;
  private lastUnread: number | null = null;

  start() {
    if (this.timer) return;
    this.load();
    this.timer = window.setInterval(() => {
      if (document.visibilityState === 'visible') this.load();
    }, 30000);
  }

  stop() {
    if (this.timer) {
      window.clearInterval(this.timer);
      this.timer = undefined;
    }
  }

  refresh() {
    this.load();
  }

  isSeen(alert: CitizenTicketAlert): boolean {
    return this.seen()[alert.ticketId] === alert.updatedAt;
  }

  markSeen(alert: CitizenTicketAlert) {
    this.persistSeen({ ...this.seen(), [alert.ticketId]: alert.updatedAt });
  }

  markAllSeen() {
    const map = { ...this.seen() };
    for (const alert of this.alerts()) {
      map[alert.ticketId] = alert.updatedAt;
    }
    this.persistSeen(map);
  }

  private load() {
    this.api.ticketAlerts().subscribe({
      next: (result) => {
        this.alerts.set(result.items);
        const unread = result.items.filter((alert) => this.seen()[alert.ticketId] !== alert.updatedAt).length;
        const previous = this.lastUnread;
        this.lastUnread = unread;
        if (previous !== null && unread > previous) {
          const diff = (unread - previous).toLocaleString('fa-IR');
          this.toast.info(`🔔 ${diff} پاسخ تازه از دفتر قضایی در تیکت‌های شما ثبت شد.`);
        }
      },
      error: () => undefined,
    });
  }

  private persistSeen(map: Record<string, string>) {
    this.seen.set(map);
    try {
      localStorage.setItem(TicketAlertsService.seenKey, JSON.stringify(map));
    } catch {
      /* ذخیره‌سازی محلی در دسترس نیست. */
    }
  }

  private loadSeen(): Record<string, string> {
    try {
      return JSON.parse(localStorage.getItem(TicketAlertsService.seenKey) ?? '{}') as Record<string, string>;
    } catch {
      return {};
    }
  }
}
