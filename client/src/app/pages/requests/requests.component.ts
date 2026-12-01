import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { RequestSummary } from '../../core/models';
import { statusClass } from '../../core/request-kinds';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { JalaliPipe, TomanPipe } from '../../shared/pipes';

type Filter = 'all' | 'open' | 'done' | 'rejected';

@Component({
  selector: 'app-requests',
  imports: [RouterLink, IconComponent, JalaliPipe, TomanPipe],
  templateUrl: './requests.component.html',
  styleUrl: './requests.component.scss',
})
export class RequestsComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly requests = signal<RequestSummary[]>([]);
  readonly loading = signal(true);
  readonly filter = signal<Filter>('all');
  readonly statusClass = statusClass;

  readonly filtered = computed(() => {
    const items = this.requests();
    switch (this.filter()) {
      case 'open':
        return items.filter((item) => item.status !== 'Completed' && item.status !== 'Rejected');
      case 'done':
        return items.filter((item) => item.status === 'Completed');
      case 'rejected':
        return items.filter((item) => item.status === 'Rejected');
      default:
        return items;
    }
  });

  readonly counts = computed(() => {
    const items = this.requests();
    return {
      all: items.length,
      open: items.filter((item) => item.status !== 'Completed' && item.status !== 'Rejected').length,
      done: items.filter((item) => item.status === 'Completed').length,
      rejected: items.filter((item) => item.status === 'Rejected').length,
    };
  });

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    this.api.requests().subscribe({
      next: (requests) => {
        this.requests.set(requests);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت درخواست‌ها انجام نشد.');
      },
    });
  }

  setFilter(filter: Filter) {
    this.filter.set(filter);
  }
}
