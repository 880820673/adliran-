import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ApiService } from '../../core/api.service';
import { CountPoint, OfficeReport } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';

@Component({
  selector: 'app-office-reports',
  imports: [IconComponent],
  templateUrl: './office-reports.component.html',
  styleUrl: './office-reports.component.scss',
})
export class OfficeReportsComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly report = signal<OfficeReport | null>(null);
  readonly loading = signal(true);

  readonly kindMax = computed(() => Math.max(1, ...(this.report()?.byKind ?? []).map((item) => item.value)));
  readonly statusMax = computed(() => Math.max(1, ...(this.report()?.byStatus ?? []).map((item) => item.value)));
  readonly monthMax = computed(() => Math.max(1, ...(this.report()?.monthly ?? []).map((item) => item.value)));

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    this.api.officeReport().subscribe({
      next: (report) => {
        this.report.set(report);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت گزارش انجام نشد.');
      },
    });
  }

  percent(value: number, max: number): number {
    return Math.round((value / max) * 100);
  }

  monthHeight(point: CountPoint): number {
    return Math.max(6, Math.round((point.value / this.monthMax()) * 100));
  }

  exportReport() {
    const report = this.report();
    if (!report) return;
    const lines: string[][] = [
      ['شاخص', 'مقدار'],
      ['کل درخواست‌ها', String(report.total)],
      ['پذیرفته شده', String(report.accepted)],
      ['تکمیل شده', String(report.completed)],
      ['نیازمند اصلاح', String(report.needsRevision)],
      ['میانگین زمان پاسخ (ساعت)', String(report.averageResponseHours)],
      [],
      ['نوع درخواست', 'تعداد'],
      ...report.byKind.map((item) => [item.label, String(item.value)]),
      [],
      ['وضعیت', 'تعداد'],
      ...report.byStatus.map((item) => [item.label, String(item.value)]),
      [],
      ['ماه', 'تعداد'],
      ...report.monthly.map((item) => [item.label, String(item.value)]),
    ];
    const csv =
      '\uFEFF' + lines.map((line) => line.map((cell) => `"${String(cell).replace(/"/g, '""')}"`).join(',')).join('\r\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8' });
    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = 'office-report.csv';
    link.click();
    URL.revokeObjectURL(link.href);
  }
}
