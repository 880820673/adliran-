import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { OfficeTicketSummary } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { JalaliPipe } from '../../shared/pipes';

@Component({
  selector: 'app-office-messages',
  imports: [RouterLink, IconComponent, JalaliPipe],
  templateUrl: './office-messages.component.html',
  styleUrl: './office-messages.component.scss',
})
export class OfficeMessagesComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly items = signal<OfficeTicketSummary[]>([]);
  readonly loading = signal(true);
  readonly search = signal('');

  readonly incoming = computed(() => this.items().filter((item) => item.status === 'Answered' || item.status === 'Open'));
  readonly unread = computed(() => this.items().filter((item) => item.status === 'Answered').length);
  readonly openThreads = computed(() => this.items().filter((item) => item.status !== 'Closed').length);

  readonly filtered = computed(() => {
    const term = this.search().trim().toLowerCase();
    const list = this.incoming();
    if (!term) return list;
    return list.filter(
      (item) =>
        item.subject.toLowerCase().includes(term) ||
        item.citizenName.toLowerCase().includes(term) ||
        item.code.toLowerCase().includes(term),
    );
  });

  ngOnInit() {
    this.load();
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
        this.toast.error('دریافت پیام‌ها انجام نشد.');
      },
    });
  }

  setSearch(value: string) {
    this.search.set(value);
  }
}
