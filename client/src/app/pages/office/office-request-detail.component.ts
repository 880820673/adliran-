import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { statusClass } from '../../core/request-kinds';
import { OfficeTicketSummary, RequestDetail } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { JalaliPipe, JalaliLongPipe, TomanPipe } from '../../shared/pipes';

type Tab = 'content' | 'info' | 'history' | 'tickets';
type ModalKind = 'revision' | 'reject' | 'approve' | 'signature' | null;

@Component({
  selector: 'app-office-request-detail',
  imports: [RouterLink, IconComponent, JalaliPipe, JalaliLongPipe, TomanPipe],
  templateUrl: './office-request-detail.component.html',
  styleUrl: './office-request-detail.component.scss',
})
export class OfficeRequestDetailComponent implements OnInit {
  readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  readonly id = this.route.snapshot.paramMap.get('id') ?? '';
  readonly detail = signal<RequestDetail | null>(null);
  readonly tickets = signal<OfficeTicketSummary[]>([]);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly tab = signal<Tab>('content');
  readonly modal = signal<ModalKind>(null);
  readonly note = signal('');
  readonly signatureCode = signal('');

  readonly statusClass = statusClass;
  readonly tabs: { key: Tab; label: string; icon: string }[] = [
    { key: 'content', label: 'موضوع و محتوا', icon: 'file-text' },
    { key: 'info', label: 'اطلاعات و طرفین', icon: 'user' },
    { key: 'history', label: 'سوابق', icon: 'clock' },
    { key: 'tickets', label: 'تیکت‌ها', icon: 'message' },
  ];

  readonly attachmentCount = computed(() => {
    const d = this.detail();
    if (!d) return 0;
    return d.attachments.length + (d.powerOfAttorneyUrl ? 1 : 0) + (d.representativeDocUrl ? 1 : 0);
  });

  readonly actionTitle = computed(() => {
    const d = this.detail();
    if (!d) return '';
    if (d.status === 'AwaitingOffice' && !d.isClaimed) return 'در انتظار پذیرش دفتر';
    switch (d.status) {
      case 'AwaitingOffice':
        return 'در حال بررسی در دفتر';
      case 'AcceptedByOffice':
        return 'بررسی نهایی در دفتر';
      case 'Revised':
        return 'بازبینی پس از اصلاح';
      case 'AwaitingCourtFee':
        return 'در انتظار تأیید پرداخت هزینه دادرسی';
      case 'AwaitingSignature':
      case 'PaymentConfirmed':
        return 'در انتظار تأیید امضا';
      case 'Completed':
        return 'سند نهایی صادر شده';
      case 'Archived':
        return 'پرونده بایگانی شده';
      case 'Rejected':
        return 'درخواست رد شده';
      case 'NeedsRevision':
        return 'در انتظار اصلاح توسط شهروند';
      default:
        return 'پیگیری وضعیت پرونده';
    }
  });

  readonly actionHint = computed(() => {
    const d = this.detail();
    if (!d) return '';
    if (d.status === 'AwaitingOffice' && !d.isClaimed) {
      return 'برای شروع بررسی، درخواست را به کارتابل دفتر اضافه کنید.';
    }
    switch (d.status) {
      case 'AwaitingOffice':
      case 'AcceptedByOffice':
        return 'مدارک و متن درخواست را بررسی کنید و نتیجه را ثبت کنید.';
      case 'Revised':
        return 'کاربر اصلاحات را ثبت کرده است؛ نتیجهٔ بازبینی را اعلام کنید.';
      case 'AwaitingCourtFee':
        return 'شهروند پرداخت را انجام داده و شناسه را از طریق تیکت اعلام می‌کند؛ پس از بررسی، پرداخت را تأیید کنید.';
      case 'AwaitingSignature':
      case 'PaymentConfirmed':
        return 'شهروند دریافت پیامک را از طریق تیکت اعلام می‌کند؛ حداکثر تا ۲ دقیقه امضا را تأیید کنید.';
      case 'Completed':
        return 'سند نهایی صادر شده و پرونده قابل آرشیو است.';
      case 'Archived':
        return 'این پرونده در بایگانی دفتر قرار دارد.';
      case 'Rejected':
        return 'درخواست توسط دفتر رد شده است.';
      case 'NeedsRevision':
        return 'در انتظار ثبت اصلاحات توسط شهروند است.';
      default:
        return 'آخرین وضعیت پرونده از همین صفحه قابل پیگیری است.';
    }
  });

  readonly canClaim = computed(() => {
    const d = this.detail();
    return !!d && !d.isClaimed && d.status === 'AwaitingOffice';
  });
  readonly canReview = computed(() => {
    const status = this.detail()?.status;
    return status === 'AcceptedByOffice' || status === 'Revised';
  });
  readonly courtFeePaid = computed(() => {
    const status = this.detail()?.status;
    return status === 'AwaitingSignature' || status === 'Completed' || status === 'Archived';
  });
  readonly courtFeeLabel = computed(() => {
    const status = this.detail()?.status;
    if (status === 'AwaitingCourtFee') return 'در انتظار پرداخت';
    if (this.courtFeePaid()) return 'پرداخت شده';
    return 'پس از تأیید دفتر';
  });
  readonly canArchive = computed(() => {
    const status = this.detail()?.status;
    return status === 'Completed';
  });
  readonly canConfirmCourtFee = computed(() => this.detail()?.status === 'AwaitingCourtFee');
  readonly canConfirmSignature = computed(() => {
    const status = this.detail()?.status;
    return status === 'AwaitingSignature' || status === 'PaymentConfirmed';
  });
  readonly hasRevision = computed(() => !!this.detail()?.revisionNote);

  ngOnInit() {
    this.load();
    this.loadTickets();
  }

  load() {
    this.loading.set(true);
    this.api.officeRequest(this.id).subscribe({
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

  loadTickets() {
    this.api.officeTicketsByRequest(this.id).subscribe({
      next: (items) => this.tickets.set(items),
      error: () => undefined,
    });
  }

  setTab(tab: Tab) {
    this.tab.set(tab);
  }

  openModal(kind: ModalKind) {
    this.note.set('');
    this.signatureCode.set('');
    this.modal.set(kind);
  }

  closeModal() {
    this.modal.set(null);
    this.note.set('');
    this.signatureCode.set('');
  }

  setNote(value: string) {
    this.note.set(value);
  }

  setSignatureCode(value: string) {
    this.signatureCode.set(value);
  }

  claim() {
    this.busy.set(true);
    this.api.claimRequest(this.id).subscribe({
      next: (detail) => {
        this.busy.set(false);
        this.detail.set(detail);
        this.toast.success('درخواست به کارتابل شما اضافه شد.');
      },
      error: (error) => {
        this.busy.set(false);
        this.toast.error(error?.error?.message ?? 'پذیرش درخواست انجام نشد.');
      },
    });
  }

  submitModal() {
    const kind = this.modal();
    const note = this.note().trim();
    if (kind === 'revision' && !note) {
      this.toast.error('توضیح موارد نیازمند اصلاح الزامی است.');
      return;
    }
    if (kind === 'signature' && !this.signatureCode().trim()) {
      this.toast.error('رمز تأیید امضا الزامی است.');
      return;
    }

    this.busy.set(true);
    if (kind === 'revision') {
      this.api.requestRevision(this.id, note).subscribe({
        next: (detail) => this.afterAction(detail, 'درخواست برای اصلاح به کاربر بازگردانده شد.'),
        error: (error) => this.failAction(error, 'ثبت درخواست اصلاح انجام نشد.'),
      });
    } else if (kind === 'reject') {
      this.api.rejectRequest(this.id, note).subscribe({
        next: (detail) => this.afterAction(detail, 'درخواست رد شد.'),
        error: (error) => this.failAction(error, 'رد درخواست انجام نشد.'),
      });
    } else if (kind === 'signature') {
      this.api.confirmSignature(this.id, this.signatureCode().trim()).subscribe({
        next: (detail) => this.afterAction(detail, 'امضا تأیید و رمز از طریق تیکت برای شهروند اعلام شد.'),
        error: (error) => this.failAction(error, 'تأیید امضا انجام نشد.'),
      });
    } else if (kind === 'approve') {
      this.api.review(this.id, true, note).subscribe({
        next: (detail) => this.afterAction(detail, 'درخواست تأیید شد و برای پرداخت هزینه دادرسی ارسال شد.'),
        error: (error) => this.failAction(error, 'تأیید درخواست انجام نشد.'),
      });
    }
  }

  confirmCourtFee() {
    this.busy.set(true);
    this.api.confirmCourtFee(this.id).subscribe({
      next: (detail) => this.afterAction(detail, 'پرداخت هزینه دادرسی تأیید شد و سند آماده امضاست.'),
      error: (error) => this.failAction(error, 'تأیید پرداخت هزینه دادرسی انجام نشد.'),
    });
  }

  confirmSignature() {
    this.openModal('signature');
  }

  archive() {
    this.busy.set(true);
    this.api.archiveRequest(this.id).subscribe({
      next: (detail) => this.afterAction(detail, 'درخواست آرشیو شد.'),
      error: (error) => this.failAction(error, 'آرشیو درخواست انجام نشد.'),
    });
  }

  private afterAction(detail: RequestDetail, message: string) {
    this.busy.set(false);
    this.detail.set(detail);
    this.closeModal();
    this.toast.success(message);
    this.loadTickets();
  }

  private failAction(error: { error?: { message?: string } }, message: string) {
    this.busy.set(false);
    this.toast.error(error?.error?.message ?? message);
  }

  ticketStatusClass(status: string): string {
    switch (status) {
      case 'Answered':
        return 'chip--success';
      case 'Closed':
        return 'chip--neutral';
      case 'InProgress':
        return 'chip--info';
      default:
        return 'chip--warning';
    }
  }

  fileSize(size: number) {
    if (size < 1024) return `${size} بایت`;
    if (size < 1024 * 1024) return `${(size / 1024).toFixed(0)} کیلوبایت`;
    return `${(size / (1024 * 1024)).toFixed(1)} مگابایت`;
  }

  newTicket() {
    void this.router.navigate(['/office/tickets/new'], { queryParams: { requestId: this.id } });
  }
}
