import { Component, DestroyRef, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { RequestDetail, TicketStatus, CitizenTicket, Attachment } from '../../core/models';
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
  readonly activeTicket = signal<string | null>(null);
  readonly replyBody = signal('');
  readonly replyFiles = signal<Attachment[]>([]);
  readonly replyUploading = signal(false);
  readonly replySending = signal(false);

  readonly isManager = computed(() => this.auth.user()?.role === 'OfficeManager');
  readonly tickets = computed(() => this.request()?.tickets ?? []);
  readonly newOfficeReplies = computed(() => this.tickets().filter((ticket) => ticket.hasNewOfficeReply).length);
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

  ticketStatusClass(status: TicketStatus) {
    switch (status) {
      case 'Answered':
        return 'chip--success';
      case 'InProgress':
        return 'chip--info';
      case 'Open':
        return 'chip--warning';
      default:
        return 'chip--neutral';
    }
  }

  startReply(ticket: CitizenTicket) {
    if (ticket.status === 'Closed') return;
    this.activeTicket.set(ticket.id);
    this.replyBody.set('');
    this.replyFiles.set([]);
  }

  cancelReply() {
    this.activeTicket.set(null);
    this.replyBody.set('');
    this.replyFiles.set([]);
  }

  onReplyFileSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;

    this.replyUploading.set(true);
    this.api.upload(file).subscribe({
      next: (attachment) => {
        this.replyUploading.set(false);
        this.replyFiles.update((files) => [...files, attachment]);
      },
      error: (error) => {
        this.replyUploading.set(false);
        this.toast.error(error?.error?.message ?? 'بارگذاری فایل انجام نشد.');
      },
    });
  }

  removeReplyFile(id: string) {
    this.replyFiles.update((files) => files.filter((file) => file.id !== id));
  }

  sendReply(ticket: CitizenTicket) {
    const request = this.request();
    if (!request || this.replySending()) return;

    const body = this.replyBody().trim();
    const files = this.replyFiles();
    if (!body && !files.length) {
      this.toast.error('متن پاسخ یا حداقل یک فایل را وارد کنید.');
      return;
    }

    this.replySending.set(true);
    this.api.replyToTicket(request.id, ticket.id, body, files.map((file) => file.id)).subscribe({
      next: (updated) => {
        this.request.set(updated);
        this.replySending.set(false);
        this.cancelReply();
        this.changed.emit(updated);
        this.toast.success('پاسخ شما ثبت و برای دفتر قضایی ارسال شد.');
      },
      error: (error) => {
        this.replySending.set(false);
        this.toast.error(error?.error?.message ?? 'ارسال پاسخ انجام نشد.');
      },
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

  partyRoleLabel(party: { role: string }): string {
    if (party.role === 'Witness') return 'مطلع/گواه';
    const kind = this.request()?.kind;
    if (kind === 'Dadkhast') return 'خوانده';
    if (kind === 'Shekvaieh') return 'مشتکی‌عنه';
    return 'طرف مقابل';
  }

  stepState(index: number) {    const request = this.request();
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
      'این سند از سامانه عدل برتر صادر شده است.',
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
