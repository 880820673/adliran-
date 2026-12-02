import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { RequestSummary } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { JalaliPipe, TomanPipe } from '../../shared/pipes';

@Component({
  selector: 'app-cartable',
  imports: [RouterLink, IconComponent, JalaliPipe, TomanPipe],
  templateUrl: './cartable.component.html',
  styleUrl: './cartable.component.scss',
})
export class CartableComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly pending = signal<RequestSummary[]>([]);
  readonly all = signal<RequestSummary[]>([]);
  readonly loading = signal(true);
  readonly search = signal('');

  readonly filtered = computed(() => {
    const query = this.search().trim();
    if (!query) return this.pending();
    return this.pending().filter(
      (item) =>
        item.citizenName.includes(query) ||
        item.subject?.includes(query) ||
        item.trackingCode.toLowerCase().includes(query.toLowerCase()),
    );
  });

  readonly stats = computed(() => {
    const all = this.all();
    return {
      pending: this.pending().length,
      completed: all.filter((item) => item.status === 'Completed').length,
      approved: all.filter((item) => item.status === 'AwaitingCourtFee' || item.status === 'AwaitingSignature').length,
      total: all.length,
    };
  });

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    this.api.cartable().subscribe({
      next: (pending) => {
        this.pending.set(pending);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت کارتابل انجام نشد.');
      },
    });

    this.api.requests().subscribe({
      next: (all) => this.all.set(all),
      error: () => undefined,
    });
  }

  setSearch(value: string) {
    this.search.set(value);
  }
}
