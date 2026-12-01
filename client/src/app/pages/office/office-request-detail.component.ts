import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { statusClass } from '../../core/request-kinds';
import { OfficeTicketSummary, RequestDetail } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { JalaliPipe, JalaliLongPipe, TomanPipe } from '../../shared/pipes';

type Tab = 'info' | 'tickets' | 'payments' | 'history';
type ModalKind = 'revision' | 'reject' | 'approve' | null;

const STEPS = ['ثبت درخواست', 'بررسی دفتر', 'پرداخت', 'امضا', 'سند نهایی'];

@Component({
  selector: 'app-office-request-detail',
  imports: [RouterLink, IconComponent, JalaliPipe, JalaliLongPipe, TomanPipe],
  templateUrl: './office-request-detail.component.html',
  styleUrl: './office-request-detail.component.scss',
})
export class OfficeRequestDetailComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  readonly id = this.route.snapshot.paramMap.get('id') ?? '';
  readonly detail = signal<RequestDetail | null>(null);
  readonly tickets = signal<OfficeTicketSummary[]>([]);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly tab = signal<Tab>('info');
  readonly modal = signal<ModalKind>(null);
  readonly note = signal('');

  readonly steps = STEPS;
  readonly statusClass = statusClass;
  readonly tabs: { key: Tab; label: string; icon: string }[] = [
    { key: 'info', label: 'اطلاعات پرونده', icon: 'file-text' },
    { key: 'tickets', label: 'تیکت‌ها', icon: 'ticket' },
    { key: 'payments', label: 'پرداخت‌ها', icon: 'wallet' },
    { key: 'history', label: 'سوابق', icon: 'clock' },
  ];

  readonly activeStep = computed(() => this.detail()?.currentStep ?? 1);

  readonly canClaim = computed(() => {
    const d = this.detail();
    return !!d && !d.isClaimed && d.status === 'AwaitingOffice';
  });
  readonly canReview = computed(() => {
    const status = this.detail()?.status;
    return status === 'AcceptedByOffice' || status === 'Revised';
  });
  readonly canConfirmPayment = computed(() => {
    const d = this.detail();
    return !!d && d.isPaid && d.status === 'AcceptedByOffice';
  });
  readonly canArchive = computed(() => {
    const status = this.detail()?.status;
    return status === 'Completed' || status === 'AwaitingSignature' || status === 'PaymentConfirmed';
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
    this.modal.set(kind);
  }

  closeModal() {
    this.modal.set(null);
    this.note.set('');
  }

  setNote(value: string) {
    this.note.set(value);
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
    } else if (kind === 'approve') {
      this.api.review(this.id, true, note).subscribe({
        next: (detail) => this.afterAction(detail, 'درخواست تأیید شد و برای امضا ارسال شد.'),
        error: (error) => this.failAction(error, 'تأیید درخواست انجام نشد.'),
      });
    }
  }

  confirmPayment() {
    this.busy.set(true);
    this.api.confirmPayment(this.id).subscribe({
      next: (detail) => this.afterAction(detail, 'پرداخت تأیید شد.'),
      error: (error) => this.failAction(error, 'تأیید پرداخت انجام نشد.'),
    });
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

  newTicket() {
    void this.router.navigate(['/office/tickets/new'], { queryParams: { requestId: this.id } });
  }
}
