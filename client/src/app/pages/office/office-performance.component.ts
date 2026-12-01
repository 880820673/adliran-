import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ApiService } from '../../core/api.service';
import { CountPoint, OfficePerformance } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';

@Component({
  selector: 'app-office-performance',
  imports: [IconComponent],
  templateUrl: './office-performance.component.html',
  styleUrl: './office-performance.component.scss',
})
export class OfficePerformanceComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly performance = signal<OfficePerformance | null>(null);
  readonly loading = signal(true);

  readonly weekMax = computed(() => Math.max(1, ...(this.performance()?.weekly ?? []).map((item) => item.value)));

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    this.api.officePerformance().subscribe({
      next: (value) => {
        this.performance.set(value);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت عملکرد انجام نشد.');
      },
    });
  }

  dayHeight(point: CountPoint): number {
    return Math.max(6, Math.round((point.value / this.weekMax()) * 100));
  }
}
