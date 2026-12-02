import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { RequestDetail } from '../../core/models';
import { statusClass } from '../../core/request-kinds';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { JalaliLongPipe, JalaliPipe, TomanPipe, FaNumberPipe } from '../../shared/pipes';

type ModalKind = 'reject' | 'archive' | null;

@Component({
  selector: 'app-admin-request-detail',
  imports: [RouterLink, IconComponent, JalaliPipe, JalaliLongPipe, TomanPipe, FaNumberPipe],
  templateUrl: './admin-request-detail.component.html',
  styleUrl: './admin-request-detail.component.scss',
})
export class AdminRequestDetailComponent implements OnInit {
  readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly toast = inject(ToastService);

  readonly id = this.route.snapshot.paramMap.get('id') ?? '';
  readonly detail = signal<RequestDetail | null>(null);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly modal = signal<ModalKind>(null);
  readonly note = signal('');

  readonly statusClass = statusClass;

  readonly attachmentCount = computed(() => {
    const detail = this.detail();
    if (!detail) return 0;
    return detail.attachments.length + (detail.powerOfAttorneyUrl ? 1 : 0) + (detail.representativeDocUrl ? 1 : 0);
  });

  readonly canAct = computed(() => {
    const status = this.detail()?.status;
    return status !== 'Rejected' && status !== 'Archived';
  });

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    this.api.adminRequest(this.id).subscribe({
      next: (detail) => {
        this.detail.set(detail);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت اطلاعات درخواست انجام نشد.');
      },
    });
  }

  openModal(kind: ModalKind) {
    this.note.set('');
    this.modal.set(kind);
  }

  closeModal() {
    this.modal.set(null);
    this.note.set('');
    this.busy.set(false);
  }

  submitModal() {
    const kind = this.modal();
    if (!kind) return;

    const note = this.note().trim();
    if (kind === 'reject' && !note) {
      this.toast.error('علت رد درخواست را وارد کنید.');
      return;
    }

    this.busy.set(true);
    this.api.adminSetRequestStatus(this.id, kind === 'reject' ? 'Rejected' : 'Archived', note || undefined).subscribe({
      next: (detail) => {
        this.busy.set(false);
        this.detail.set(detail);
        this.closeModal();
        this.toast.success(kind === 'reject' ? 'درخواست رد شد.' : 'درخواست آرشیو شد.');
      },
      error: (error) => {
        this.busy.set(false);
        this.toast.error(error?.error?.message ?? 'تغییر وضعیت درخواست انجام نشد.');
      },
    });
  }

  fileSize(size: number) {
    if (size < 1024) return `${size} بایت`;
    if (size < 1024 * 1024) return `${(size / 1024).toFixed(0)} کیلوبایت`;
    return `${(size / (1024 * 1024)).toFixed(1)} مگابایت`;
  }
}
