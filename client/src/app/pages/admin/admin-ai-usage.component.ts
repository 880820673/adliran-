import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ApiService } from '../../core/api.service';
import { AdminAiUsage } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { FaNumberPipe, JalaliLongPipe } from '../../shared/pipes';

@Component({
  selector: 'app-admin-ai-usage',
  imports: [IconComponent, FaNumberPipe, JalaliLongPipe],
  templateUrl: './admin-ai-usage.component.html',
  styleUrl: './admin-ai-usage.component.scss',
})
export class AdminAiUsageComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly data = signal<AdminAiUsage | null>(null);
  readonly loading = signal(true);

  readonly maxOperation = computed(() =>
    Math.max(1, ...(this.data()?.byOperation.map((item) => item.totalTokens) ?? [0])),
  );
  readonly maxModel = computed(() => Math.max(1, ...(this.data()?.byModel.map((item) => item.totalTokens) ?? [0])));
  readonly maxDaily = computed(() => Math.max(1, ...(this.data()?.daily.map((item) => item.totalTokens) ?? [0])));

  ngOnInit() {
    this.load();
  }

  load(year?: number, month?: number) {
    this.loading.set(true);
    const params = year && month ? { year, month } : {};
    this.api.adminAiUsage(params).subscribe({
      next: (result) => {
        this.data.set(result);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت گزارش مصرف توکن انجام نشد.');
      },
    });
  }

  prevMonth() {
    const data = this.data();
    if (!data) return;
    if (data.month === 1) {
      this.load(data.year - 1, 12);
    } else {
      this.load(data.year, data.month - 1);
    }
  }

  nextMonth() {
    const data = this.data();
    if (!data) return;
    if (data.month === 12) {
      this.load(data.year + 1, 1);
    } else {
      this.load(data.year, data.month + 1);
    }
  }

  goCurrent() {
    this.load();
  }

  percent(value: number, max: number) {
    if (value <= 0) return 0;
    return Math.max(4, Math.round((value * 100) / max));
  }
}