import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { AdminVerification } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { FaNumberPipe, JalaliPipe } from '../../shared/pipes';

@Component({
  selector: 'app-admin-verifications',
  imports: [FormsModule, IconComponent, JalaliPipe, FaNumberPipe],
  templateUrl: './admin-verifications.component.html',
  styleUrl: './admin-verifications.component.scss',
})
export class AdminVerificationsComponent implements OnInit, OnDestroy {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly items = signal<AdminVerification[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = 20;
  readonly loading = signal(true);
  readonly status = signal('Pending');

  readonly selected = signal<AdminVerification | null>(null);
  readonly cardUrl = signal<string | null>(null);
  readonly selfieUrl = signal<string | null>(null);
  readonly detailLoading = signal(false);
  readonly note = signal('');
  readonly busy = signal(false);

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize)));
  readonly rangeStart = computed(() => (this.total() === 0 ? 0 : (this.page() - 1) * this.pageSize + 1));
  readonly rangeEnd = computed(() => Math.min(this.page() * this.pageSize, this.total()));

  readonly filters = [
    { value: 'Pending', label: 'در انتظار بررسی' },
    { value: 'Verified', label: 'تأییدشده' },
    { value: 'Rejected', label: 'ردشده' },
    { value: '', label: 'همه' },
  ];

  ngOnInit(): void {
    this.load();
  }

  ngOnDestroy(): void {
    this.clearImages();
  }

  load(): void {
    this.loading.set(true);
    this.api.adminVerifications({ status: this.status(), page: this.page(), pageSize: this.pageSize }).subscribe({
      next: (result) => {
        this.items.set(result.items);
        this.total.set(result.total);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت درخواست‌های تأیید هویت انجام نشد.');
      },
    });
  }

  setStatus(value: string): void {
    this.status.set(value);
    this.page.set(1);
    this.load();
  }

  goPage(page: number): void {
    if (page < 1 || page > this.totalPages()) {
      return;
    }

    this.page.set(page);
    this.load();
  }

  open(item: AdminVerification): void {
    this.selected.set(item);
    this.note.set('');
    this.clearImages();
    this.detailLoading.set(true);

    this.api.verificationFile(item.cardUrl).subscribe({
      next: (blob) => this.cardUrl.set(URL.createObjectURL(blob)),
      error: () => undefined,
    });

    this.api.verificationFile(item.selfieUrl).subscribe({
      next: (blob) => {
        this.selfieUrl.set(URL.createObjectURL(blob));
        this.detailLoading.set(false);
      },
      error: () => this.detailLoading.set(false),
    });
  }

  close(): void {
    this.selected.set(null);
    this.clearImages();
  }

  decide(approve: boolean): void {
    const item = this.selected();
    if (!item) {
      return;
    }

    this.busy.set(true);
    this.api.adminVerificationDecision(item.id, approve, this.note().trim() || undefined).subscribe({
      next: () => {
        this.busy.set(false);
        this.toast.success(approve ? 'هویت کاربر تأیید شد.' : 'درخواست تأیید هویت رد شد.');
        this.close();
        this.load();
      },
      error: (error) => {
        this.busy.set(false);
        this.toast.error(error?.error?.message ?? 'ثبت نتیجه انجام نشد.');
      },
    });
  }

  scorePercent(item: AdminVerification): number {
    return Math.round((item.score ?? 0) * 100);
  }

  statusClass(status: string): string {
    if (status === 'Verified') return 'chip--success';
    if (status === 'Rejected') return 'chip--danger';
    return 'chip--warning';
  }

  private clearImages(): void {
    const card = this.cardUrl();
    if (card) {
      URL.revokeObjectURL(card);
    }

    const selfie = this.selfieUrl();
    if (selfie) {
      URL.revokeObjectURL(selfie);
    }

    this.cardUrl.set(null);
    this.selfieUrl.set(null);
  }
}
