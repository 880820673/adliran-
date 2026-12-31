import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AdminDashboard } from '../../core/models';
import { statusClass } from '../../core/request-kinds';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { FaNumberPipe, JalaliPipe, TomanPipe } from '../../shared/pipes';

@Component({
  selector: 'app-admin-dashboard',
  imports: [RouterLink, IconComponent, JalaliPipe, TomanPipe, FaNumberPipe],
  templateUrl: './admin-dashboard.component.html',
  styleUrl: './admin-dashboard.component.scss',
})
export class AdminDashboardComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly data = signal<AdminDashboard | null>(null);
  readonly loading = signal(true);

  readonly maxStatus = computed(() => Math.max(1, ...(this.data()?.statusBreakdown.map((item) => item.value) ?? [0])));
  readonly maxMonthly = computed(() => Math.max(1, ...(this.data()?.monthly.map((item) => item.value) ?? [0])));
  readonly maxTokens = computed(() =>
    Math.max(1, ...(this.data()?.aiUsage?.byOperation.map((item) => item.totalTokens) ?? [0])),
  );

  readonly completionRate = computed(() => {
    const data = this.data();
    if (!data || data.totalRequests === 0) return 0;
    return Math.round((data.completedRequests * 100) / data.totalRequests);
  });

  statusClass = statusClass;

  readonly stageFlow = [
    { label: 'پذیرش دفتر', status: 'AwaitingOffice', icon: 'hourglass', hint: 'در انتظار بررسی کارشناس' },
    { label: 'هزینهٔ دادرسی', status: 'AwaitingCourtFee', icon: 'credit-card', hint: 'در انتظار اعلام و پرداخت' },
    { label: 'امضای نهایی', status: 'AwaitingSignature', icon: 'file-signature', hint: 'در انتظار امضای طرفین' },
    { label: 'تکمیل‌شده', status: 'Completed', icon: 'check-circle', hint: 'سند آمادهٔ چاپ' },
  ];

  private readonly statusLabels: Record<string, string> = {
    AwaitingOffice: 'در انتظار پذیرش دفتر',
    AwaitingCourtFee: 'در انتظار پرداخت هزینه دادرسی',
    AwaitingSignature: 'در انتظار امضا',
    Completed: 'تکمیل شده',
  };

  stageCount(status: string) {
    const label = this.statusLabels[status];
    return this.data()?.statusBreakdown.find((item) => item.label === label)?.value ?? 0;
  }

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    this.api.adminDashboard().subscribe({
      next: (data) => {
        this.data.set(data);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت اطلاعات داشبورد مدیریت انجام نشد.');
      },
    });
  }

  percent(value: number, max: number) {
    return Math.max(4, Math.round((value * 100) / max));
  }
}
