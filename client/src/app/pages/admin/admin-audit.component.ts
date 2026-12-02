import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ApiService } from '../../core/api.service';
import { AuditLog } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { FaNumberPipe, JalaliLongPipe } from '../../shared/pipes';

@Component({
  selector: 'app-admin-audit',
  imports: [IconComponent, JalaliLongPipe, FaNumberPipe],
  templateUrl: './admin-audit.component.html',
  styleUrl: './admin-audit.component.scss',
})
export class AdminAuditComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly items = signal<AuditLog[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = 25;
  readonly loading = signal(true);
  readonly search = signal('');

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize)));
  readonly rangeStart = computed(() => (this.total() === 0 ? 0 : (this.page() - 1) * this.pageSize + 1));
  readonly rangeEnd = computed(() => Math.min(this.page() * this.pageSize, this.total()));

  private searchTimer?: ReturnType<typeof setTimeout>;

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    this.api.adminAudit({ search: this.search(), page: this.page(), pageSize: this.pageSize }).subscribe({
      next: (result) => {
        this.items.set(result.items);
        this.total.set(result.total);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت لاگ اقدامات انجام نشد.');
      },
    });
  }

  onSearch(value: string) {
    this.search.set(value);
    this.page.set(1);
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.load(), 350);
  }

  goPage(page: number) {
    this.page.set(Math.min(Math.max(1, page), this.totalPages()));
    this.load();
  }

  entityLabel(entityType: string) {
    switch (entityType) {
      case 'User':
        return 'کاربر';
      case 'Request':
        return 'درخواست';
      case 'Contact':
        return 'مخاطب';
      case 'OfficeTicket':
        return 'تیکت';
      default:
        return entityType;
    }
  }
}
