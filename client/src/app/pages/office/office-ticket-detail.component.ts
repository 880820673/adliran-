import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { OfficeTicketDetail } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { JalaliLongPipe, JalaliPipe } from '../../shared/pipes';

type Tab = 'info' | 'messages';

@Component({
  selector: 'app-office-ticket-detail',
  imports: [RouterLink, IconComponent, JalaliPipe, JalaliLongPipe],
  templateUrl: './office-ticket-detail.component.html',
  styleUrl: './office-ticket-detail.component.scss',
})
export class OfficeTicketDetailComponent implements OnInit {
  readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly toast = inject(ToastService);

  readonly id = this.route.snapshot.paramMap.get('id') ?? '';
  readonly ticket = signal<OfficeTicketDetail | null>(null);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly tab = signal<Tab>('info');
  readonly message = signal('');
  readonly closeOpen = signal(false);
  readonly closeReason = signal('');

  readonly tabs: { key: Tab; label: string; icon: string }[] = [
    { key: 'info', label: 'اطلاعات تیکت', icon: 'info' },
    { key: 'messages', label: 'پیام‌ها', icon: 'message' },
  ];

  readonly isClosed = computed(() => this.ticket()?.status === 'Closed');

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    this.api.officeTicket(this.id).subscribe({
      next: (ticket) => {
        this.ticket.set(ticket);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت تیکت انجام نشد.');
      },
    });
  }

  setTab(tab: Tab) {
    this.tab.set(tab);
  }

  setMessage(value: string) {
    this.message.set(value);
  }

  setCloseReason(value: string) {
    this.closeReason.set(value);
  }

  statusClass(status: string): string {
    switch (status) {
      case 'Answered':
        return 'chip--success';
      case 'Closed':
        return 'chip--neutral';
      case 'InProgress':
        return 'chip--info';
      default:
        return 'chip--warning';
    }
  }

  send() {
    const body = this.message().trim();
    if (!body) {
      this.toast.error('متن پیام را وارد کنید.');
      return;
    }
    this.busy.set(true);
    this.api.sendTicketMessage(this.id, body).subscribe({
      next: (ticket) => {
        this.busy.set(false);
        this.ticket.set(ticket);
        this.message.set('');
        this.tab.set('messages');
      },
      error: (error) => {
        this.busy.set(false);
        this.toast.error(error?.error?.message ?? 'ارسال پیام انجام نشد.');
      },
    });
  }

  start() {
    this.busy.set(true);
    this.api.startTicket(this.id).subscribe({
      next: (ticket) => {
        this.busy.set(false);
        this.ticket.set(ticket);
        this.toast.success('وضعیت تیکت به «در حال بررسی» تغییر کرد.');
      },
      error: (error) => {
        this.busy.set(false);
        this.toast.error(error?.error?.message ?? 'تغییر وضعیت انجام نشد.');
      },
    });
  }

  openClose() {
    this.closeReason.set('');
    this.closeOpen.set(true);
  }

  cancelClose() {
    this.closeOpen.set(false);
  }

  submitClose() {
    this.busy.set(true);
    this.api.closeTicket(this.id, this.closeReason().trim() || undefined).subscribe({
      next: (ticket) => {
        this.busy.set(false);
        this.ticket.set(ticket);
        this.closeOpen.set(false);
        this.toast.success('تیکت بسته شد.');
      },
      error: (error) => {
        this.busy.set(false);
        this.toast.error(error?.error?.message ?? 'بستن تیکت انجام نشد.');
      },
    });
  }

  fileSize(size: number) {
    if (size < 1024) return `${size} بایت`;
    if (size < 1024 * 1024) return `${(size / 1024).toFixed(0)} کیلوبایت`;
    return `${(size / (1024 * 1024)).toFixed(1)} مگابایت`;
  }
}
