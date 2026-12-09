import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { statusClass } from '../../core/request-kinds';
import { OfficeRequestScope, OfficeSummary, RequestSummary } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { JalaliPipe } from '../../shared/pipes';
import { RequestPdfComponent } from '../../shared/request-pdf.component';

interface Deadline {
  text: string;
  tone: 'success' | 'warning' | 'danger' | 'muted';
}

@Component({
  selector: 'app-office-list',
  imports: [RouterLink, IconComponent, JalaliPipe, RequestPdfComponent],
  templateUrl: './office-list.component.html',
  styleUrl: './office-list.component.scss',
})
export class OfficeListComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  readonly scope = (this.route.snapshot.data['scope'] as OfficeRequestScope) ?? 'mine';
  readonly items = signal<RequestSummary[]>([]);
  readonly summary = signal<OfficeSummary | null>(null);
  readonly loading = signal(true);
  readonly claiming = signal<string | null>(null);
  /** درخواستی که پیش‌نمایش سندش در مودال باز است. */
  readonly previewing = signal<RequestSummary | null>(null);
  readonly search = signal('');
  readonly kind = signal('');
  readonly status = signal('');
  readonly assignee = signal('me');
  readonly page = signal(1);
  readonly pageSize = 10;

  readonly statusClass = statusClass;

  readonly kindOptions = [
    { value: 'Ekharnameh', label: 'اظهارنامه' },
    { value: 'Dadkhast', label: 'دادخواست' },
    { value: 'Shekvaieh', label: 'شکوائیه' },
    { value: 'Layeh', label: 'لایحه' },
  ];

  readonly statusOptions = [
    { value: 'AwaitingOffice', label: 'در انتظار پذیرش دفتر' },
    { value: 'AcceptedByOffice', label: 'پذیرفته شده توسط دفتر' },
    { value: 'NeedsRevision', label: 'نیازمند ویرایش' },
    { value: 'Revised', label: 'ویرایش شده' },
    { value: 'AwaitingCourtFee', label: 'در انتظار پرداخت هزینه دادرسی' },
    { value: 'AwaitingSignature', label: 'در انتظار امضا' },
    { value: 'PaymentConfirmed', label: 'پرداخت تأییدشده' },
    { value: 'Completed', label: 'تکمیل شده' },
    { value: 'Rejected', label: 'رد شده' },
    { value: 'Archived', label: 'آرشیو' },
  ];

  readonly title = computed(() => {
    switch (this.scope) {
      case 'pool':
        return 'درخواست‌های باز';
      case 'completed':
        return 'درخواست‌های تکمیل‌شده';
      default:
        return 'درخواست‌های من';
    }
  });

  readonly subtitle = computed(() => {
    switch (this.scope) {
      case 'pool':
        return 'درخواست‌هایی که هنوز به هیچ دفتری اختصاص نیافته‌اند؛ با پذیرش، درخواست وارد کارتابل شما می‌شود.';
      case 'completed':
        return 'پرونده‌هایی که در دفتر شما به پایان رسیده یا آرشیو شده‌اند.';
      default:
        return 'درخواست‌هایی که در جریان بررسی دفتر شما هستند.';
    }
  });

  readonly filtered = computed(() => {
    const term = this.search().trim().toLowerCase();
    return this.items().filter((item) => {
      if (this.kind() && item.kind !== this.kind()) return false;
      if (this.status() && item.status !== this.status()) return false;
      if (!term) return true;
      return (
        item.trackingCode.toLowerCase().includes(term) ||
        (item.subject ?? '').toLowerCase().includes(term) ||
        item.citizenName.toLowerCase().includes(term)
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
    this.api.officeSummary().subscribe({ next: (value) => this.summary.set(value), error: () => undefined });
  }

  load() {
    this.loading.set(true);
    this.api.officeRequests(this.scope, { assignee: this.assignee() }).subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
        this.page.set(1);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت درخواست‌ها انجام نشد.');
      },
    });
  }

  changeAssignee(value: string) {
    this.assignee.set(value);
    this.load();
  }

  setSearch(value: string) {
    this.search.set(value);
    this.page.set(1);
  }

  setKind(value: string) {
    this.kind.set(value);
    this.page.set(1);
  }

  setStatus(value: string) {
    this.status.set(value);
    this.page.set(1);
  }

  goPage(page: number) {
    this.page.set(Math.min(Math.max(1, page), this.totalPages()));
  }

  openPreview(item: RequestSummary) {
    this.previewing.set(item);
  }

  closePreview() {
    this.previewing.set(null);
  }

  claim(item: RequestSummary) {
    this.claiming.set(item.id);
    this.api.claimRequest(item.id).subscribe({
      next: () => {
        this.claiming.set(null);
        this.previewing.set(null);
        this.toast.success('درخواست به کارتابل شما اضافه شد.');
        void this.router.navigate(['/office/requests', item.id]);
      },
      error: (error) => {
        this.claiming.set(null);
        this.toast.error(error?.error?.message ?? 'پذیرش درخواست انجام نشد.');
      },
    });
  }

  deadline(item: RequestSummary): Deadline {
    if (!item.dueAt) return { text: '—', tone: 'muted' };
    const target = new Date(item.dueAt).getTime();
    const diff = target - Date.now();
    if (diff <= 0) return { text: 'مهلت گذشته', tone: 'danger' };
    const hours = Math.floor(diff / 3_600_000);
    const minutes = Math.floor((diff % 3_600_000) / 60_000);
    let text: string;
    if (hours >= 24) {
      text = `${(Math.floor(hours / 24)).toLocaleString('fa-IR')} روز و ${(hours % 24).toLocaleString('fa-IR')} ساعت`;
    } else {
      text = `${hours.toLocaleString('fa-IR')} ساعت و ${minutes.toLocaleString('fa-IR')} دقیقه`;
    }
    const tone = hours < 6 ? 'danger' : hours < 24 ? 'warning' : 'success';
    return { text, tone };
  }

  timeOf(value: string | undefined): string {
    if (!value) return '';
    return new Intl.DateTimeFormat('fa-IR', { hour: '2-digit', minute: '2-digit' }).format(new Date(value));
  }

  exportExcel() {
    const rows = this.filtered();
    if (!rows.length) {
      this.toast.info('داده‌ای برای دانلود وجود ندارد.');
      return;
    }
    const header = ['کد پیگیری', 'وضعیت', 'نوع', 'موضوع', 'درخواست‌دهنده', 'تاریخ ثبت', 'تاریخ به‌روزرسانی', 'مبلغ'];
    const lines = rows.map((item) => [
      item.trackingCode,
      item.statusLabel,
      item.kindLabel,
      item.subject ?? '',
      item.citizenName,
      new Intl.DateTimeFormat('fa-IR-u-ca-persian').format(new Date(item.createdAt)),
      new Intl.DateTimeFormat('fa-IR-u-ca-persian').format(new Date(item.updatedAt)),
      item.amount,
    ]);
    const csv = '\uFEFF' + [header, ...lines].map((line) => line.map((cell) => `"${String(cell).replace(/"/g, '""')}"`).join(',')).join('\r\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8' });
    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = `office-${this.scope}.csv`;
    link.click();
    URL.revokeObjectURL(link.href);
  }
}
