import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { RequestSummary } from '../../core/models';
import { statusClass } from '../../core/request-kinds';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { FaNumberPipe, JalaliPipe, TomanPipe } from '../../shared/pipes';

@Component({
  selector: 'app-admin-requests',
  imports: [RouterLink, IconComponent, JalaliPipe, TomanPipe, FaNumberPipe],
  templateUrl: './admin-requests.component.html',
  styleUrl: './admin-requests.component.scss',
})
export class AdminRequestsComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly items = signal<RequestSummary[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = 20;
  readonly loading = signal(true);
  readonly search = signal('');
  readonly status = signal('');
  readonly kind = signal('');
  readonly paid = signal('');

  readonly statusClass = statusClass;

  readonly kindOptions = [
    { value: 'Ekharnameh', label: 'اظهارنامه' },
    { value: 'Dadkhast', label: 'دادخواست' },
    { value: 'Shekvaieh', label: 'شکوائیه' },
    { value: 'Layeh', label: 'لایحه' },
  ];

  readonly statusOptions = [
    { value: 'Draft', label: 'در حال تکمیل' },
    { value: 'AwaitingPayment', label: 'در انتظار پرداخت' },
    { value: 'AwaitingOffice', label: 'در انتظار پذیرش دفتر' },
    { value: 'AcceptedByOffice', label: 'پذیرفته شده توسط دفتر' },
    { value: 'NeedsRevision', label: 'نیازمند ویرایش' },
    { value: 'Revised', label: 'ویرایش شده' },
    { value: 'PaymentConfirmed', label: 'پرداخت تأییدشده' },
    { value: 'AwaitingCourtFee', label: 'در انتظار هزینه دادرسی' },
    { value: 'AwaitingSignature', label: 'در انتظار امضا' },
    { value: 'Completed', label: 'تکمیل شده' },
    { value: 'Rejected', label: 'رد شده' },
    { value: 'Archived', label: 'آرشیو' },
  ];

  readonly stageTabs = [
    { value: 'AwaitingOffice', label: 'بررسی دفتر' },
    { value: 'AwaitingCourtFee', label: 'هزینهٔ دادرسی' },
    { value: 'AwaitingSignature', label: 'انتظار امضا' },
    { value: 'NeedsRevision', label: 'نیازمند ویرایش' },
    { value: 'Completed', label: 'تکمیل‌شده' },
  ];

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize)));
  readonly rangeStart = computed(() => (this.total() === 0 ? 0 : (this.page() - 1) * this.pageSize + 1));
  readonly rangeEnd = computed(() => Math.min(this.page() * this.pageSize, this.total()));

  private searchTimer?: ReturnType<typeof setTimeout>;

  ngOnInit() {
    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params) => {
      this.status.set(params.get('status') ?? '');
      this.kind.set(params.get('kind') ?? '');
      this.paid.set(params.get('paid') ?? '');
      this.page.set(1);
      this.load();
    });
  }

  load() {
    this.loading.set(true);
    this.api
      .adminRequests({
        search: this.search(),
        status: this.status(),
        kind: this.kind(),
        paid: this.paid(),
        page: this.page(),
        pageSize: this.pageSize,
      })
      .subscribe({
        next: (result) => {
          this.items.set(result.items);
          this.total.set(result.total);
          this.loading.set(false);
        },
        error: () => {
          this.loading.set(false);
          this.toast.error('دریافت درخواست‌ها انجام نشد.');
        },
      });
  }

  onSearch(value: string) {
    this.search.set(value);
    this.page.set(1);
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.load(), 350);
  }

  setFilter(key: 'status' | 'kind' | 'paid', value: string) {
    if (key === 'status') this.status.set(value);
    if (key === 'kind') this.kind.set(value);
    if (key === 'paid') this.paid.set(value);

    const queryParams: Record<string, string> = {};
    if (this.status()) queryParams['status'] = this.status();
    if (this.kind()) queryParams['kind'] = this.kind();
    if (this.paid()) queryParams['paid'] = this.paid();

    this.router.navigate([], { relativeTo: this.route, queryParams, replaceUrl: true });
  }

  goPage(page: number) {
    this.page.set(Math.min(Math.max(1, page), this.totalPages()));
    this.load();
  }
}
