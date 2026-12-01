import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { OfficeTicketSummary, Option } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { JalaliPipe } from '../../shared/pipes';

interface Deadline {
  text: string;
  tone: 'success' | 'warning' | 'danger' | 'muted';
}

@Component({
  selector: 'app-office-tickets',
  imports: [RouterLink, IconComponent, JalaliPipe],
  templateUrl: './office-tickets.component.html',
  styleUrl: './office-tickets.component.scss',
})
export class OfficeTicketsComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly items = signal<OfficeTicketSummary[]>([]);
  readonly categories = signal<Option[]>([]);
  readonly loading = signal(true);
  readonly search = signal('');
  readonly status = signal('');
  readonly category = signal('');
  readonly page = signal(1);
  readonly pageSize = 10;

  readonly statusOptions = [
    { value: 'Open', label: 'در انتظار بررسی' },
    { value: 'InProgress', label: 'در حال بررسی' },
    { value: 'Answered', label: 'پاسخ داده شده' },
    { value: 'Closed', label: 'بسته شده' },
  ];

  readonly filtered = computed(() => {
    const term = this.search().trim().toLowerCase();
    return this.items().filter((item) => {
      if (this.status() && item.status !== this.status()) return false;
      if (this.category() && item.category !== this.category()) return false;
      if (!term) return true;
      return (
        item.code.toLowerCase().includes(term) ||
        item.subject.toLowerCase().includes(term) ||
        item.citizenName.toLowerCase().includes(term) ||
        item.requestTrackingCode.toLowerCase().includes(term)
      );
    });
  });

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.filtered().length / this.pageSize)));
  readonly paged = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.filtered().slice(start, start + this.pageSize);
  });
  readonly pages = computed(() => Array.from({ length: this.totalPages() }, (_, index) => index + 1));
  readonly rangeStart = computed(() => (this.filtered().length === 0 ? 0 : (this.page() - 1) * this.pageSize + 1));
  readonly rangeEnd = computed(() => Math.min(this.page() * this.pageSize, this.filtered().length));

  ngOnInit() {
    this.load();
    this.api.ticketCategories().subscribe({ next: (value) => this.categories.set(value), error: () => undefined });
  }

  load() {
    this.loading.set(true);
    this.api.officeTickets().subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت تیکت‌ها انجام نشد.');
      },
    });
  }

  setSearch(value: string) {
    this.search.set(value);
    this.page.set(1);
  }

  setStatus(value: string) {
    this.status.set(value);
    this.page.set(1);
  }

  setCategory(value: string) {
    this.category.set(value);
    this.page.set(1);
  }

  goPage(page: number) {
    this.page.set(Math.min(Math.max(1, page), this.totalPages()));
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

  deadline(item: OfficeTicketSummary): Deadline {
    if (!item.dueAt) return { text: '—', tone: 'muted' };
    const diff = new Date(item.dueAt).getTime() - Date.now();
    if (item.status === 'Closed') return { text: 'بسته شده', tone: 'muted' };
    if (diff <= 0) return { text: 'مهلت گذشته', tone: 'danger' };
    const hours = Math.floor(diff / 3_600_000);
    const minutes = Math.floor((diff % 3_600_000) / 60_000);
    const text =
      hours >= 24
        ? `${Math.floor(hours / 24).toLocaleString('fa-IR')} روز و ${(hours % 24).toLocaleString('fa-IR')} ساعت`
        : `${hours.toLocaleString('fa-IR')} ساعت و ${minutes.toLocaleString('fa-IR')} دقیقه`;
    const tone = hours < 6 ? 'danger' : hours < 24 ? 'warning' : 'success';
    return { text, tone };
  }

  exportExcel() {
    const rows = this.filtered();
    if (!rows.length) {
      this.toast.info('داده‌ای برای دانلود وجود ندارد.');
      return;
    }
    const header = ['کد تیکت', 'موضوع', 'وضعیت', 'دسته‌بندی', 'درخواست‌دهنده', 'کد درخواست', 'تاریخ ثبت', 'آخرین به‌روزرسانی'];
    const lines = rows.map((item) => [
      item.code,
      item.subject,
      item.statusLabel,
      item.category,
      item.citizenName,
      item.requestTrackingCode,
      new Intl.DateTimeFormat('fa-IR-u-ca-persian').format(new Date(item.createdAt)),
      new Intl.DateTimeFormat('fa-IR-u-ca-persian').format(new Date(item.updatedAt)),
    ]);
    const csv =
      '\uFEFF' +
      [header, ...lines].map((line) => line.map((cell) => `"${String(cell).replace(/"/g, '""')}"`).join(',')).join('\r\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8' });
    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = 'office-tickets.csv';
    link.click();
    URL.revokeObjectURL(link.href);
  }
}
