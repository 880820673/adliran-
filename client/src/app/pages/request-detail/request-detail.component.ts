import { Component, DestroyRef, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { RequestDetail } from '../../core/models';
import { statusClass } from '../../core/request-kinds';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { JalaliLongPipe, JalaliPipe, TomanPipe } from '../../shared/pipes';

type Tab = 'content' | 'info' | 'tickets' | 'history';

@Component({
  selector: 'app-request-detail',
  imports: [RouterLink, IconComponent, JalaliPipe, JalaliLongPipe, TomanPipe],
  templateUrl: './request-detail.component.html',
  styleUrl: './request-detail.component.scss',
})
export class RequestDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  readonly auth = inject(AuthService);
  readonly embedded = input(false);
  readonly showAction = input(true);
  readonly loaded = output<RequestDetail>();
  readonly changed = output<RequestDetail>();

  readonly request = signal<RequestDetail | null>(null);
  readonly loading = signal(true);
  readonly tab = signal<Tab>('content');
  readonly submitting = signal(false);
  readonly reviewNote = signal('');

  readonly isManager = computed(() => this.auth.user()?.role === 'OfficeManager');
  readonly steps = [
    'درخواست‌کننده',
    'طرف‌های سند',
    'محتوا و ضمائم',
    'جزئیات و پیش‌نمایش',
    'پرداخت جهت ارسال',
    'بررسی دفتر',
    'هزینه دادرسی',
    'امضا',
    'سند نهایی',
  ];
  readonly stepHints = [
    'ثبت و ارسال درخواست',
    'ثبت مخاطبین',
    'متن و مدارک',
    'بازبینی پیش از پرداخت',
    'ارسال به دفاتر قضایی',
    'بررسی کارشناس دفتر',
    'پرداخت پس از تأیید دفتر',
    'امضای الکترونیکی',
    'صدور سند نهایی',
  ];

  readonly activeStep = computed(() => {
    const request = this.request();
    if (!request) return 1;
    switch (request.status) {
      case 'Draft':
        return Math.min(Math.max(request.currentStep, 1), 4);
      case 'AwaitingPayment':
        return 5;
      case 'AwaitingOffice':
      case 'AcceptedByOffice':
      case 'Revised':
      case 'Rejected':
        return 6;
      case 'NeedsRevision':
        return 3;
      case 'AwaitingCourtFee':
        return 7;
      case 'PaymentConfirmed':
      case 'AwaitingSignature':
        return 8;
      case 'Completed':
      case 'Archived':
        return 9;
      default:
        return 4;
    }
  });

  ngOnInit() {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params) => {
      const id = params.get('id');
      if (id) this.load(id);
    });
  }

  load(id: string) {
    this.loading.set(true);
    this.api.request(id).subscribe({
      next: (request) => {
        this.request.set(request);
        this.loading.set(false);
        this.loaded.emit(request);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت اطلاعات درخواست انجام نشد.');
      },
    });
  }

  reload() {
    const id = this.request()?.id;
    if (id) this.load(id);
  }

  pay() {
    const request = this.request();
    if (!request) return;
    this.submitting.set(true);
    this.api.pay(request.id).subscribe({
      next: (updated) => {
        this.request.set(updated);
        this.submitting.set(false);
        this.changed.emit(updated);
        this.toast.success('پرداخت با موفقیت انجام شد و درخواست به دفاتر قضایی ارسال شد.');
      },
      error: (error) => {
        this.submitting.set(false);
        this.toast.error(error?.error?.message ?? 'پرداخت انجام نشد.');
      },
    });
  }

  payCourtFee() {
    const request = this.request();
    if (!request) return;
    this.submitting.set(true);
    this.api.payCourtFee(request.id).subscribe({
      next: (updated) => {
        this.request.set(updated);
        this.submitting.set(false);
        this.changed.emit(updated);
        this.toast.success('هزینه دادرسی پرداخت شد و سند آماده امضاست.');
      },
      error: (error) => {
        this.submitting.set(false);
        this.toast.error(error?.error?.message ?? 'پرداخت هزینه دادرسی انجام نشد.');
      },
    });
  }

  sign() {
    const request = this.request();
    if (!request) return;
    this.submitting.set(true);
    this.api.sign(request.id).subscribe({
      next: (updated) => {
        this.request.set(updated);
        this.submitting.set(false);
        this.changed.emit(updated);
        this.toast.success('سند شما امضا و نهایی شد.');
      },
      error: (error) => {
        this.submitting.set(false);
        this.toast.error(error?.error?.message ?? 'امضای سند انجام نشد.');
      },
    });
  }

  review(approve: boolean) {
    const request = this.request();
    if (!request) return;
    this.submitting.set(true);
    this.api.review(request.id, approve, this.reviewNote() || undefined).subscribe({
      next: (updated) => {
        this.request.set(updated);
        this.submitting.set(false);
        this.changed.emit(updated);
        this.toast.success(
          approve ? 'درخواست تأیید شد و برای پرداخت هزینه دادرسی آماده شد.' : 'درخواست رد شد.',
        );
      },
      error: (error) => {
        this.submitting.set(false);
        this.toast.error(error?.error?.message ?? 'ثبت نتیجه بررسی انجام نشد.');
      },
    });
  }

  backToEdit() {
    const request = this.request();
    if (!request) return;
    void this.router.navigate(['/requests', request.id, 'wizard', 4]);
  }

  newRequest() {
    void this.router.navigate(['/requests/new']);
  }

  stepState(index: number) {
    const request = this.request();
    if (!request) return 'todo';
    if (request.status === 'Rejected' && index === this.activeStep()) return 'danger';
    if (index < this.activeStep()) return 'done';
    if (index === this.activeStep()) return 'current';
    return 'todo';
  }

  downloadFinal() {
    const request = this.request();
    if (!request) return;
    const content = [
      `سند نهایی ${request.kindLabel}`,
      `کد رهگیری: ${request.trackingCode}`,
      `درخواست‌دهنده: ${request.citizen.fullName}`,
      `موضوع: ${request.subject ?? '-'}`,
      `متن: ${request.content ?? '-'}`,
      `مبلغ: ${request.amount.toLocaleString('fa-IR')} تومان`,
      `هزینه دادرسی: ${request.courtFee.toLocaleString('fa-IR')} تومان`,
      `تاریخ ثبت: ${new Date(request.createdAt).toLocaleDateString('fa-IR')}`,
      '',
      'این سند از سامانه عدل‌ایران صادر شده است.',
    ].join('\n');

    const blob = new Blob([content], { type: 'text/plain;charset=utf-8' });
    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = `${request.trackingCode}.txt`;
    link.click();
    URL.revokeObjectURL(link.href);
  }

  downloadAll() {
    const files = this.request()?.attachments ?? [];
    if (!files.length) {
      this.toast.info('ضمیمه‌ای برای دانلود وجود ندارد.');
      return;
    }
    files.forEach((file) => window.open(this.api.fileUrl(file.url), '_blank'));
  }

  fileSize(size: number) {
    if (size < 1024) return `${size} بایت`;
    if (size < 1024 * 1024) return `${(size / 1024).toFixed(0)} کیلوبایت`;
    return `${(size / (1024 * 1024)).toFixed(1)} مگابایت`;
  }

  statusClass = statusClass;

  setTab(tab: Tab) {
    this.tab.set(tab);
  }

  copyTracking() {
    const code = this.request()?.trackingCode;
    if (!code) return;
    void navigator.clipboard?.writeText(code);
    this.toast.success('کد رهگیری کپی شد.');
  }
}
