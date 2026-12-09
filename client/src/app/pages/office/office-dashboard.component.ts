import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { OfficePerformance, OfficeReport, OfficeSummary, RequestSummary } from '../../core/models';
import { statusClass } from '../../core/request-kinds';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';

interface Deadline {
  text: string;
  tone: 'success' | 'warning' | 'danger' | 'muted';
}

@Component({
  selector: 'app-office-dashboard',
  imports: [RouterLink, IconComponent],
  templateUrl: './office-dashboard.component.html',
  styleUrl: './office-dashboard.component.scss',
})
export class OfficeDashboardComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly summary = signal<OfficeSummary | null>(null);
  readonly report = signal<OfficeReport | null>(null);
  readonly performance = signal<OfficePerformance | null>(null);
  readonly mine = signal<RequestSummary[]>([]);
  readonly loading = signal(true);

  readonly statusClass = statusClass;

  readonly today = this.formatToday();

  private formatToday(): string {
    const parts = new Intl.DateTimeFormat('fa-IR-u-ca-persian', {
      weekday: 'long',
      day: 'numeric',
      month: 'long',
      year: 'numeric',
    }).formatToParts(new Date());
    const part = (type: string) => parts.find((item) => item.type === type)?.value ?? '';
    return `${part('weekday')} ${part('day')} ${part('month')} ${part('year')}`;
  }

  readonly officeCodeFa = computed(() =>
    (this.summary()?.officeCode ?? '').replace(/\d/g, (digit) => '۰۱۲۳۴۵۶۷۸۹'[Number(digit)]),
  );

  /** نزدیک‌ترین پرونده‌های در جریان؛ مرتب بر اساس مهلت. */
  readonly activeMine = computed(() => {
    const far = Number.MAX_SAFE_INTEGER;
    return this.mine()
      .filter((item) => item.status !== 'Completed' && item.status !== 'Archived')
      .slice()
      .sort((a, b) => {
        const left = a.dueAt ? new Date(a.dueAt).getTime() : far;
        const right = b.dueAt ? new Date(b.dueAt).getTime() : far;
        return left - right;
      })
      .slice(0, 5);
  });

  readonly kindMax = computed(() => Math.max(1, ...(this.report()?.byKind ?? []).map((item) => item.value)));
  readonly monthMax = computed(() => Math.max(1, ...(this.report()?.monthly ?? []).map((item) => item.value)));
  readonly weekMax = computed(() => Math.max(1, ...(this.performance()?.weekly ?? []).map((item) => item.value)));

  readonly scorePercent = computed(() => Math.min(100, Math.round(((this.performance()?.score ?? 0) / 30) * 100)));

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    forkJoin({
      summary: this.api.officeSummary(),
      report: this.api.officeReport(),
      performance: this.api.officePerformance(),
      mine: this.api.officeRequests('mine'),
    }).subscribe({
      next: (result) => {
        this.summary.set(result.summary);
        this.report.set(result.report);
        this.performance.set(result.performance);
        this.mine.set(result.mine);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت اطلاعات داشبورد انجام نشد.');
      },
    });
  }

  percent(value: number, max: number): number {
    return Math.max(2, Math.round((value / Math.max(1, max)) * 100));
  }

  deadline(item: RequestSummary): Deadline {
    if (!item.dueAt) return { text: 'بدون مهلت', tone: 'muted' };
    const diff = new Date(item.dueAt).getTime() - Date.now();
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
}
