import { Component, DestroyRef, ElementRef, OnInit, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { RequestDetail, RequestSignature, CitizenTicket, Attachment, OfficeOption, OfficeTicketSummary, PaymentMethod } from '../../core/models';
import { statusClass } from '../../core/request-kinds';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { PetitionDocumentComponent } from '../../shared/petition-document.component';
import { JalaliDateTimePipe, JalaliLongPipe, JalaliPipe, TomanPipe } from '../../shared/pipes';

type Tab = 'content' | 'info';

@Component({
  selector: 'app-request-detail',
  imports: [
    RouterLink,
    IconComponent,
    PetitionDocumentComponent,
    JalaliPipe,
    JalaliLongPipe,
    JalaliDateTimePipe,
    TomanPipe,
    NgTemplateOutlet,
  ],
  templateUrl: './request-detail.component.html',
  styleUrl: './request-detail.component.scss',
})
export class RequestDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  /** تایمر به‌روزرسانی خودکار مرحلهٔ امضا. */
  private signaturePollTimer?: ReturnType<typeof setInterval>;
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
  readonly dispatchMode = signal<'Auto' | 'List' | 'Qr'>('Auto');
  readonly isUrgent = signal(false);
  readonly paymentMethod = signal<PaymentMethod>('Direct');
  readonly walletBalance = signal(0);
  readonly walletEnough = computed(() => this.walletBalance() >= (this.request()?.amount ?? 0));
  /** نام دفتری که هم‌اکنون درخواست در دست آن است. */
  readonly reviewOfficeName = computed(() => {
    const request = this.request();
    return request?.officeName || request?.targetOfficeName || 'دفتر قضایی';
  });
  /** متن مهلت دفتر بر اساس نوع درخواست و فوریت آن. */
  readonly deadlineLabel = computed(() => {
    if (this.isUrgent()) return '۲ ساعت';
    switch (this.request()?.kind) {
      case 'Dadkhast':
        return '۸ ساعت';
      case 'Layeh':
        return '۴ ساعت';
      case 'Ekharnameh':
      case 'Shekvaieh':
        return '۶ ساعت';
      default:
        return '۲ ساعت';
    }
  });
  readonly offices = signal<OfficeOption[]>([]);
  readonly selectedOfficeId = signal<string | null>(null);
  readonly qrOpen = signal(false);
  readonly qrError = signal('');
  readonly qrHint = signal('');
  readonly qrStarting = signal(false);
  readonly qrVideo = viewChild<ElementRef<HTMLVideoElement>>('qrVideo');
  readonly officePickerOpen = signal(false);
  readonly officeQuery = signal('');
  readonly officesLoading = signal(false);
  /** استانی که در آکاردئون فهرست دفاتر باز است. */
  readonly openProvince = signal<string | null>(null);
  readonly selectedOffice = computed(
    () => this.offices().find((office) => office.id === this.selectedOfficeId()) ?? null,
  );
  /** دفاتر فعال به‌صورت درخت استان ← دفتر برای انتخاب در مدال. */
  readonly officeTree = computed(() => {
    const term = this.officeQuery().trim();
    const matches = this.offices().filter(
      (office) =>
        !term ||
        office.name.includes(term) ||
        (office.provinceName ?? '').includes(term) ||
        (office.cityName ?? '').includes(term) ||
        (office.officeCode ?? '').includes(term) ||
        (office.mobile ?? '').includes(term),
    );

    const provinces = new Map<string, OfficeOption[]>();
    for (const office of matches) {
      const province = office.provinceName?.trim() || 'سایر استان‌ها';
      if (!provinces.has(province)) provinces.set(province, []);
      provinces.get(province)!.push(office);
    }

    return Array.from(provinces, ([name, offices]) => ({
      name,
      count: offices.length,
      offices: [...offices].sort(
        (a, b) =>
          (a.cityName ?? '').localeCompare(b.cityName ?? '', 'fa') ||
          a.name.localeCompare(b.name, 'fa'),
      ),
    }));
  });
  private qrStream: MediaStream | null = null;
  readonly activeTicket = signal<string | null>(null);
  readonly replyBody = signal('');
  readonly replyFiles = signal<Attachment[]>([]);
  readonly replyUploading = signal(false);
  readonly replySending = signal(false);
  readonly ticketFormOpen = signal(false);
  readonly historyModalOpen = signal(false);
  readonly ticketsModalOpen = signal(false);
  readonly ticketCategory = signal('تکمیل پرداخت');
  readonly ticketSubject = signal('');
  readonly ticketDescription = signal('');
  readonly ticketPaymentCode = signal('');
  readonly ticketFiles = signal<Attachment[]>([]);
  readonly ticketUploading = signal(false);
  readonly ticketSending = signal(false);
  readonly busy = signal(false);
  readonly paymentAnnouncing = signal(false);
  readonly managerModal = signal<'revision' | 'reject' | 'signature' | null>(null);
  readonly managerNote = signal('');
  readonly signatureCode = signal('');
  readonly signatureTarget = signal<RequestSignature | null>(null);
  /** کدی که شهروند از پیامک امضا دریافت و در سامانه ثبت می‌کند. */
  readonly citizenSignatureCode = signal('');
  readonly submittingSignatureCode = signal(false);
  readonly signatureCodeCopied = signal(false);
  /** فایل سند قضایی که مدیر در مرحلهٔ تأیید نهایی بارگذاری می‌کند. */
  readonly finalDocFile = signal<File | null>(null);
  /** کد رهگیری سند قضایی صادرشده که مدیر دفتر ثبت می‌کند. */
  readonly finalDocCode = signal('');
  /** فایل پیش‌نویس آماده‌شده در سخا. */
  readonly draftFile = signal<File | null>(null);
  readonly sakhaCode = signal('');
  readonly sakhaPaymentCode = signal('');
  readonly sakhaDescription = signal('');
  readonly sakhaSaving = signal(false);
  readonly sakhaModalOpen = signal(false);
  /** مدال تأیید نهایی پیش‌نویس توسط شهروند. */
  readonly draftConfirmOpen = signal(false);
  readonly draftApproving = signal(false);
  readonly draftReturnMode = signal(false);
  readonly draftReturnReason = signal('');
  readonly draftReturning = signal(false);
  readonly draftChecks = signal([false, false, false, false]);
  readonly officeTickets = signal<OfficeTicketSummary[]>([]);
  readonly officeMode = this.router.url.startsWith('/office');
  readonly ticketCategories = [
    'اصلاح اطلاعات درخواست',
    'تکمیل مدارک و مستندات',
    'هماهنگی تماس و امضای الکترونیکی',
    'عدم امکان برقراری تماس با مشتری',
    'تکمیل پرداخت',
    'اعلام علت عدم امکان ادامه رسیدگی',
  ];

  readonly isManager = computed(() => this.auth.user()?.role === 'OfficeManager');
  readonly paymentStage = computed(() => {
    const status = this.request()?.status;
    return status === 'Draft' || status === 'AwaitingPayment';
  });
  /** در مرحلهٔ پرداخت هزینه دادرسی و امضا، خلاصهٔ پرونده و تب‌های محتوا نمایش داده نمی‌شود. */
  readonly hideCaseSummary = computed(() => {
    const status = this.request()?.status;
    return (
      this.paymentStage() ||
      status === 'AwaitingCourtFee' ||
      status === 'AwaitingSignature' ||
      status === 'PaymentConfirmed'
    );
  });
  readonly tickets = computed(() => this.request()?.tickets ?? []);
  /** شهروند پرداخت هزینه دادرسی را اعلام کرده است. */
  readonly paymentAnnounced = computed(() =>
    this.tickets().some(
      (ticket) => ticket.category === 'تکمیل پرداخت' && ticket.subject === 'اعلام پرداخت هزینه دادرسی',
    ),
  );
  readonly allDraftChecked = computed(() => this.draftChecks().every(Boolean));
  readonly attachmentCount = computed(() => {
    const request = this.request();
    if (!request) return 0;
    return (
      request.attachments.length +
      (request.powerOfAttorneyUrl ? 1 : 0) +
      (request.representativeDocUrl ? 1 : 0)
    );
  });
  readonly newOfficeReplies = computed(() => this.tickets().filter((ticket) => ticket.hasNewOfficeReply).length);
  readonly ticketCount = computed(() =>
    this.isManager() ? this.officeTickets().length : this.tickets().length,
  );

  readonly managerActionTitle = computed(() => {
    const request = this.request();
    if (!request) return '';
    if (request.status === 'AwaitingOffice' && !request.isClaimed) return 'در انتظار پذیرش دفتر';
    switch (request.status) {
      case 'AwaitingOffice':
        return 'در حال بررسی در دفتر';
      case 'AcceptedByOffice':
        return 'بررسی نهایی در دفتر';
      case 'Revised':
        return 'بازبینی پس از اصلاح';
      case 'AwaitingCourtFee':
        return 'در انتظار پرداخت هزینه دادرسی توسط شهروند';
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

  readonly managerActionHint = computed(() => {
    const request = this.request();
    if (!request) return '';
    if (request.status === 'AwaitingOffice' && !request.isClaimed) {
      return 'برای شروع بررسی، درخواست را به کارتابل دفتر اضافه کنید.';
    }
    switch (request.status) {
      case 'AwaitingOffice':
      case 'AcceptedByOffice':
        return 'مدارک و متن درخواست را بررسی کنید، اطلاعات را در سخا ثبت کنید و پیش‌نویس را برای پرداخت ارسال کنید.';
      case 'Revised':
        return 'کاربر اصلاحات را ثبت کرده است؛ نتیجهٔ بازبینی را اعلام کنید یا اطلاعات سخا را به‌روزرسانی کنید.';
      case 'AwaitingCourtFee':
        return 'شهروند پرداخت هزینه دادرسی را انجام می‌دهد و با اعلام او پرونده خودکار به مرحلهٔ امضا می‌رود.';
      case 'AwaitingSignature':
      case 'PaymentConfirmed':
        return 'شهروند دریافت پیامک را از طریق تیکت اعلام می‌کند؛ حداکثر تا ۲ دقیقه امضا را تأیید کنید.';
      case 'Completed':
        return 'سند قضایی بارگذاری شده و پرونده قابل آرشیو است.';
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
    const request = this.request();
    return !!request && !request.isClaimed && request.status === 'AwaitingOffice';
  });
  readonly canReview = computed(() => {
    const status = this.request()?.status;
    return status === 'AcceptedByOffice' || status === 'Revised';
  });
  readonly canConfirmSignature = computed(() => {
    const status = this.request()?.status;
    return status === 'AwaitingSignature' || status === 'PaymentConfirmed';
  });
  readonly canArchive = computed(() => this.request()?.status === 'Completed');
  readonly courtFeePaid = computed(() => {
    const status = this.request()?.status;
    return (
      status === 'AwaitingSignature' ||
      status === 'PaymentConfirmed' ||
      status === 'Completed' ||
      status === 'Archived'
    );
  });
  readonly courtFeeLabel = computed(() => {
    const status = this.request()?.status;
    if (status === 'AwaitingCourtFee') return 'در انتظار پرداخت';
    if (this.courtFeePaid()) return 'پرداخت شده';
    return 'پس از تأیید دفتر';
  });
  readonly managerStageBoxes = [
    { n: 1, title: 'ثبت اطلاعات درخواست', hint: 'اسناد، خواهان‌ها، طرف مقابل، وکیل، نماینده، قیم و شرح' },
    { n: 2, title: 'ضمائم', hint: 'فایل‌های پیوست و مدارک بارگذاری‌شده' },
    { n: 3, title: 'جزئیات و پیش‌نمایش', hint: 'سند ثبت‌شده و اطلاعات نهایی' },
    { n: 4, title: 'پرداخت جهت ارسال', hint: 'هزینه خدمات و ارسال به دفاتر قضایی' },
    { n: 5, title: 'بررسی دفتر', hint: 'بررسی سند، ثبت اطلاعات سخا و ارسال به پرداخت' },
    { n: 6, title: 'پرداخت هزینه دادرسی', hint: 'شناسه پرداخت در سامانه آپ' },
    { n: 7, title: 'امضا', hint: 'پیامک و مهلت ۲ دقیقه' },
    { n: 8, title: 'سند نهایی', hint: 'دریافت و دانلود سند' },
  ];
  readonly managerCurrentStage = computed(() => {
    const step = this.activeStep();
    if (step <= 3) return 1;
    return Math.min(step - 1, 8);
  });
  readonly managerStage = signal<number | null>(null);
  readonly managerStepsOpen = signal(false);
  readonly managerStageView = computed(() => this.managerStage() ?? this.managerCurrentStage());
  readonly managerProgress = computed(() =>
    Math.round(((this.managerStageView() - 1) / this.managerStageBoxes.length) * 100),
  );
  readonly plaintiffParties = computed(
    () => this.request()?.parties.filter((party) => party.role === 'Plaintiff') ?? [],
  );
  readonly signatures = computed(() => this.request()?.signatures ?? []);
  readonly signatureCodeSubmitted = computed(() => !!this.request()?.signatureCode);
  readonly pendingSignatures = computed(() => this.signatures().filter((signature) => !signature.isSigned));
  /** تأیید نهایی است و باید فایل سند قضایی و کد رهگیری آن ثبت شود. */
  readonly needsFinalDocument = computed(() => {
    const status = this.request()?.status;
    if (status !== 'AwaitingSignature' && status !== 'PaymentConfirmed') return false;
    return this.pendingSignatures().length <= 1;
  });
  readonly signedSignatureCount = computed(
    () => this.signatures().filter((signature) => signature.isSigned).length,
  );
  readonly defendantParties = computed(
    () =>
      this.request()?.parties.filter(
        (party) => party.role === 'Defendant' || party.role === 'Witness',
      ) ?? [],
  );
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
    'شناسه پرداخت و سامانه آپ',
    'پیامک و مهلت ۲ دقیقه',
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
    this.destroyRef.onDestroy(() => this.stopSignaturePolling());
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params) => {
      const id = params.get('id');
      if (id) this.load(id);
    });
    this.loadWallet();
  }

  private loadWallet() {
    if (this.isManager()) return;
    this.api.wallet().subscribe({
      next: (wallet) => {
        this.walletBalance.set(wallet.balance ?? 0);
        if (this.walletEnough() && this.paymentMethod() !== 'Wallet' && !this.userPickedMethod) {
          this.paymentMethod.set('Wallet');
        } else if (!this.walletEnough() && this.paymentMethod() === 'Wallet' && !this.userPickedMethod) {
          this.paymentMethod.set('Direct');
        }
      },
      error: () => undefined,
    });
  }

  private userPickedMethod = false;

  pickPaymentMethod(method: PaymentMethod) {
    if (method === 'Wallet' && !this.walletEnough()) {
      this.toast.info('موجودی کیف پول کافی نیست؛ ابتدا از بخش کیف پول آن را افزایش دهید یا پرداخت مستقیم را انتخاب کنید.');
      return;
    }
    this.userPickedMethod = true;
    this.paymentMethod.set(method);
  }

  ticketStatusClass(status: string) {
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

  toggleTicketForm() {
    if (this.ticketFormOpen()) {
      this.cancelTicketForm();
      return;
    }
    this.ticketFormOpen.set(true);
  }

  cancelTicketForm() {
    this.ticketFormOpen.set(false);
    this.ticketCategory.set('تکمیل پرداخت');
    this.ticketSubject.set('');
    this.ticketDescription.set('');
    this.ticketPaymentCode.set('');
    this.ticketFiles.set([]);
  }

  onTicketFileSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;

    this.ticketUploading.set(true);
    this.api.upload(file).subscribe({
      next: (attachment) => {
        this.ticketUploading.set(false);
        this.ticketFiles.update((files) => [...files, attachment]);
      },
      error: (error) => {
        this.ticketUploading.set(false);
        this.toast.error(error?.error?.message ?? 'بارگذاری فایل انجام نشد.');
      },
    });
  }

  removeTicketFile(id: string) {
    this.ticketFiles.update((files) => files.filter((file) => file.id !== id));
  }

  openHistoryModal() {
    this.historyModalOpen.set(true);
  }

  closeHistoryModal() {
    this.historyModalOpen.set(false);
  }

  openTicketsModal() {
    this.ticketsModalOpen.set(true);
    if (this.isManager()) this.loadOfficeTickets();
  }

  closeTicketsModal() {
    this.ticketsModalOpen.set(false);
  }

  openTicketForm(kind: 'payment' | 'signature') {
    const request = this.request();
    if (!request) return;

    this.ticketsModalOpen.set(true);
    this.ticketFormOpen.set(true);

    if (kind === 'payment') {
      this.ticketCategory.set('تکمیل پرداخت');
      this.ticketSubject.set('اعلام شناسه پرداخت هزینه دادرسی');
      this.ticketPaymentCode.set(request.courtFeePaymentCode ?? '');
      this.ticketDescription.set(
        `شناسه پرداخت هزینه دادرسی پرونده ${request.trackingCode}:\n` +
          `شناسه پرداخت: ${request.courtFeePaymentCode ?? ''}\n` +
          `مبلغ اعلام‌شده توسط سامانه دادگستری: \n` +
          'تصویر رسید پرداخت در سامانه آپ را نیز پیوست می‌کنم. لطفاً پس از بررسی، تأیید پرداخت را اعلام فرمایید.',
      );
    } else {
      this.ticketCategory.set('هماهنگی تماس و امضای الکترونیکی');
      this.ticketSubject.set('اعلام پیامک امضای الکترونیکی');
      this.ticketPaymentCode.set('');
      this.ticketDescription.set(
        `پیامک امضای الکترونیکی پرونده ${request.trackingCode} را دریافت کردم. ` +
          'خواهشمند است در اسرع وقت و در مهلت ۲ دقیقه‌ای، امضا را در سامانه قوه قضاییه اعلام فرمایید.',
      );
    }

    setTimeout(() => {
      document.querySelector('.ticket-compose')?.scrollIntoView({ behavior: 'smooth', block: 'center' });
    }, 150);
  }

  sendTicket() {
    const request = this.request();
    if (!request || this.ticketSending()) return;

    const subject = this.ticketSubject().trim();
    const paymentCode = this.ticketPaymentCode().trim();
    let description = this.ticketDescription().trim();
    if (!subject || !description) {
      this.toast.error('موضوع و متن تیکت را وارد کنید.');
      return;
    }

    if (paymentCode && !description.includes(paymentCode)) {
      description = `شناسه پرداخت: ${paymentCode}\n\n${description}`;
    }

    this.ticketSending.set(true);
    this.api
      .createRequestTicket(request.id, {
        category: this.ticketCategory(),
        subject,
        description,
        paymentCode: paymentCode || null,
        attachmentIds: this.ticketFiles().map((file) => file.id),
      })
      .subscribe({
        next: (updated) => {
          this.request.set(updated);
          this.ticketSending.set(false);
          this.cancelTicketForm();
          this.changed.emit(updated);
          this.toast.success('تیکت شما برای مدیر دفتر ثبت شد.');
        },
        error: (error) => {
          this.ticketSending.set(false);
          this.toast.error(error?.error?.message ?? 'ثبت تیکت انجام نشد.');
        },
      });
  }

  load(id: string) {
    this.loading.set(true);
    this.api.request(id).subscribe({
      next: (request) => {
        this.request.set(request);
        this.sakhaCode.set(request.sakhaTrackingCode ?? '');
        this.sakhaPaymentCode.set(request.courtFeePaymentCode ?? '');
        this.sakhaDescription.set(request.reviewNote ?? '');
        this.draftFile.set(null);
        this.draftConfirmOpen.set(false);
        this.draftReturnMode.set(false);
        this.draftChecks.set([false, false, false, false]);
        this.dispatchMode.set(
          request.dispatchMode === 'List' || request.dispatchMode === 'Qr'
            ? request.dispatchMode
            : 'Auto',
        );
        this.selectedOfficeId.set(request.targetOfficeId ?? null);
        this.isUrgent.set(request.isUrgent ?? false);
        this.userPickedMethod = false;
        this.paymentMethod.set(this.walletEnough() ? 'Wallet' : 'Direct');
        if (request.targetOfficeId) this.loadOffices();
        this.loading.set(false);
        if (this.isManager()) this.loadOfficeTickets();
        this.ensureSignaturePolling(request);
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

  /** در مراحل امضا، بررسی دفتر و پرداخت هزینه دادرسی، صفحه هر چند ثانیه به‌روزرسانی می‌شود تا تغییر وضعیت فوراً دیده شود. */
  private ensureSignaturePolling(request: RequestDetail) {
    const active =
      request.status === 'AwaitingSignature' ||
      request.status === 'PaymentConfirmed' ||
      request.status === 'AwaitingCourtFee' ||
      request.status === 'AcceptedByOffice' ||
      (request.status === 'AwaitingOffice' && !!request.returnedFromOfficeName);
    if (!active) {
      this.stopSignaturePolling();
      return;
    }
    if (this.signaturePollTimer) return;
    this.signaturePollTimer = setInterval(() => {
      const id = this.request()?.id;
      if (!id) return;
      this.api.request(id).subscribe({
        next: (detail) => {
          const previousStatus = this.request()?.status;
          this.request.set(detail);
          if (previousStatus !== detail.status) {
            // با تغییر وضعیت (مثلاً اعلام پرداخت هزینه دادرسی توسط شهروند) صفحه به‌صورت زنده به مرحلهٔ جدید می‌رود.
            this.managerStage.set(null);
            this.changed.emit(detail);
            if (this.isManager()) this.loadOfficeTickets();
          }
          this.ensureSignaturePolling(detail);
        },
        error: () => undefined,
      });
    }, 3000);
  }

  private stopSignaturePolling() {
    if (this.signaturePollTimer) {
      clearInterval(this.signaturePollTimer);
      this.signaturePollTimer = undefined;
    }
  }

  /** ثبت کد پیامکی امضا توسط شهروند. */
  submitSignatureCode() {
    const request = this.request();
    if (!request || this.submittingSignatureCode()) return;
    const code = this.citizenSignatureCode().trim();
    if (!code) {
      this.toast.error('کد پیامکی امضا را وارد کنید.');
      return;
    }

    this.submittingSignatureCode.set(true);
    this.api.submitSignatureCode(request.id, code).subscribe({
      next: (detail) => {
        this.submittingSignatureCode.set(false);
        this.citizenSignatureCode.set('');
        this.request.set(detail);
        this.changed.emit(detail);
        this.toast.success('کد امضا ثبت شد و برای مدیر دفتر قابل مشاهده است.');
      },
      error: (error) => {
        this.submittingSignatureCode.set(false);
        this.toast.error(error?.error?.message ?? 'ثبت کد امضا انجام نشد.');
      },
    });
  }

  async copySignatureCode() {
    const code = this.request()?.signatureCode;
    if (!code) return;
    const copied = await this.writeClipboard(code);
    if (copied) {
      this.signatureCodeCopied.set(true);
      this.toast.success('کد امضا کپی شد؛ می‌توانید آن را در سامانه سخا وارد کنید.');
      setTimeout(() => this.signatureCodeCopied.set(false), 2000);
    } else {
      this.toast.error('کپی کد انجام نشد؛ کد را دستی انتخاب کنید.');
    }
  }

  private async writeClipboard(text: string): Promise<boolean> {
    try {
      await navigator.clipboard.writeText(text);
      return true;
    } catch {
      // در مرورگرهای بدون دسترسی کلیپ‌بورد از روش جایگزین استفاده می‌شود.
    }

    try {
      const area = document.createElement('textarea');
      area.value = text;
      area.style.position = 'fixed';
      area.style.opacity = '0';
      document.body.appendChild(area);
      area.select();
      const copied = document.execCommand('copy');
      document.body.removeChild(area);
      return copied;
    } catch {
      return false;
    }
  }

  loadOfficeTickets() {
    const id = this.request()?.id;
    if (!id) return;
    this.api.officeTicketsByRequest(id).subscribe({
      next: (items) => this.officeTickets.set(items),
      error: () => undefined,
    });
  }

  newOfficeTicket() {
    const id = this.request()?.id;
    if (!id) return;
    void this.router.navigate(['/office/tickets/new'], { queryParams: { requestId: id } });
  }

  openManagerModal(kind: 'revision' | 'reject' | 'signature') {
    this.managerNote.set('');
    this.signatureCode.set(this.request()?.signatureCode ?? '');
    this.signatureTarget.set(null);
    this.resetFinalDocument();
    if (kind === 'signature') {
      const pending = this.pendingSignatures();
      if (pending.length === 1) {
        this.signatureTarget.set(pending[0]);
        this.managerModal.set('signature');
        return;
      }
      if (pending.length > 1) {
        this.managerStage.set(7);
        this.managerStepsOpen.set(false);
        this.managerModal.set(null);
        return;
      }
    }
    this.managerModal.set(kind);
  }

  /** رفتن به مرحلهٔ بررسی دفتر و باز کردن مدال ثبت اطلاعات سخا. */
  openSakhaReview() {
    this.managerStage.set(5);
    this.managerStepsOpen.set(false);
    this.managerModal.set(null);
    this.openSakhaModal();
  }

  openSakhaModal() {
    this.sakhaModalOpen.set(true);
  }

  closeSakhaModal() {
    this.sakhaModalOpen.set(false);
    this.draftFile.set(null);
  }

  openSignatureModal(signature: RequestSignature) {
    this.signatureCode.set(this.request()?.signatureCode ?? '');
    this.signatureTarget.set(signature);
    this.resetFinalDocument();
    this.managerModal.set('signature');
  }

  closeManagerModal() {
    this.managerModal.set(null);
    this.managerNote.set('');
    this.signatureCode.set('');
    this.signatureTarget.set(null);
    this.resetFinalDocument();
  }

  private resetFinalDocument() {
    this.finalDocFile.set(null);
    this.finalDocCode.set('');
  }

  onFinalDocSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;

    const extension = file.name.split('.').pop()?.toLowerCase() ?? '';
    if (!['jpg', 'jpeg', 'png', 'pdf'].includes(extension)) {
      this.toast.error('فقط فایل‌های JPG، PNG و PDF مجاز هستند.');
      return;
    }
    if (file.size > 5 * 1024 * 1024) {
      this.toast.error('حجم فایل باید کمتر از ۵ مگابایت باشد.');
      return;
    }
    this.finalDocFile.set(file);
  }

  removeFinalDoc() {
    this.finalDocFile.set(null);
  }

  onDraftSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (file) this.acceptDraft(file);
  }

  onDraftDropped(event: DragEvent) {
    event.preventDefault();
    const file = event.dataTransfer?.files?.[0];
    if (file) this.acceptDraft(file);
  }

  private acceptDraft(file: File) {
    const extension = file.name.split('.').pop()?.toLowerCase() ?? '';
    if (!['jpg', 'jpeg', 'png', 'pdf'].includes(extension)) {
      this.toast.error('فقط فایل‌های JPG، PNG و PDF مجاز هستند.');
      return;
    }
    if (file.size > 5 * 1024 * 1024) {
      this.toast.error('حجم فایل باید کمتر از ۵ مگابایت باشد.');
      return;
    }
    this.draftFile.set(file);
  }

  removeDraft() {
    this.draftFile.set(null);
  }

  /** ثبت اطلاعات سخا و ارسال درخواست به مرحلهٔ پرداخت هزینه دادرسی. */
  submitSakhaReview() {
    const request = this.request();
    if (!request || this.sakhaSaving()) return;

    const sakhaCode = this.sakhaCode().trim();
    const paymentCode = this.sakhaPaymentCode().trim();
    const description = this.sakhaDescription().trim();
    if (!this.draftFile()) {
      this.toast.error('بارگذاری فایل پیش‌نویس الزامی است.');
      return;
    }
    if (!sakhaCode) {
      this.toast.error('کد پیگیری سخا را وارد کنید.');
      return;
    }
    if (!paymentCode) {
      this.toast.error('شناسه پرداخت را وارد کنید.');
      return;
    }

    this.sakhaSaving.set(true);
    this.api.upload(this.draftFile()!, 'پیش‌نویس سخا').subscribe({
      next: (attachment) => {
        this.api
          .review(request.id, true, description || undefined, {
            sakhaTrackingCode: sakhaCode,
            courtFeePaymentCode: paymentCode,
            draftDocumentUrl: attachment.url,
            draftDocumentName: attachment.fileName,
            draftAttachmentId: attachment.id,
          })
          .subscribe({
            next: (detail) => {
              this.sakhaSaving.set(false);
              this.draftFile.set(null);
              this.sakhaModalOpen.set(false);
              this.afterManagerAction(detail, 'اطلاعات سخا ثبت و درخواست برای پرداخت هزینه دادرسی ارسال شد.');
            },
            error: (error) => {
              this.sakhaSaving.set(false);
              this.toast.error(error?.error?.message ?? 'ارسال به پرداخت انجام نشد.');
            },
          });
      },
      error: (error) => {
        this.sakhaSaving.set(false);
        this.toast.error(error?.error?.message ?? 'بارگذاری فایل پیش‌نویس انجام نشد.');
      },
    });
  }

  claim() {
    const id = this.request()?.id;
    if (!id || this.busy()) return;
    this.busy.set(true);
    this.api.claimRequest(id).subscribe({
      next: (detail) => {
        this.busy.set(false);
        this.request.set(detail);
        this.changed.emit(detail);
        this.toast.success('درخواست به کارتابل شما اضافه شد.');
      },
      error: (error) => {
        this.busy.set(false);
        this.toast.error(error?.error?.message ?? 'پذیرش درخواست انجام نشد.');
      },
    });
  }

  submitManagerModal() {
    const id = this.request()?.id;
    const kind = this.managerModal();
    if (!id || !kind) return;

    const note = this.managerNote().trim();
    if (kind === 'revision' && !note) {
      this.toast.error('توضیح موارد نیازمند اصلاح الزامی است.');
      return;
    }
    if (kind === 'signature' && !this.signatureCode().trim()) {
      this.toast.error('رمز تأیید امضا الزامی است.');
      return;
    }
    if (kind === 'signature' && this.needsFinalDocument()) {
      if (!this.finalDocCode().trim()) {
        this.toast.error('کد رهگیری سند قضایی الزامی است.');
        return;
      }
      if (!this.finalDocFile()) {
        this.toast.error('بارگذاری فایل سند قضایی الزامی است.');
        return;
      }
    }

    this.busy.set(true);
    if (kind === 'revision') {
      this.api.requestRevision(id, note).subscribe({
        next: (detail) => this.afterManagerAction(detail, 'درخواست برای اصلاح به کاربر بازگردانده شد.'),
        error: (error) => this.failManagerAction(error, 'ثبت درخواست اصلاح انجام نشد.'),
      });
    } else if (kind === 'reject') {
      this.api.rejectRequest(id, note).subscribe({
        next: (detail) => this.afterManagerAction(detail, 'درخواست رد شد.'),
        error: (error) => this.failManagerAction(error, 'رد درخواست انجام نشد.'),
      });
    } else if (kind === 'signature') {
      const target = this.signatureTarget();
      const confirm = (finalDocument?: { url: string; name: string; code: string; attachmentId?: string }) => {
        this.api.confirmSignature(id, this.signatureCode().trim(), target?.id, finalDocument).subscribe({
          next: (detail) =>
            this.afterManagerAction(
              detail,
              target
                ? `امضای ${target.signerName} (${target.signerRoleLabel}) تأیید شد.`
                : 'امضا تأیید و رمز از طریق تیکت برای شهروند اعلام شد.',
            ),
          error: (error) => this.failManagerAction(error, 'تأیید امضا انجام نشد.'),
        });
      };

      const file = this.needsFinalDocument() ? this.finalDocFile() : null;
      if (file) {
        this.api.upload(file, 'سند قضایی').subscribe({
          next: (attachment) =>
            confirm({
              url: attachment.url,
              name: attachment.fileName,
              code: this.finalDocCode().trim(),
              attachmentId: attachment.id,
            }),
          error: (error) => this.failManagerAction(error, 'بارگذاری سند قضایی انجام نشد.'),
        });
      } else {
        confirm();
      }
    }
  }

  /** شروع پرداخت: اگر پیش‌نویس تأیید نشده باشد، ابتدا مدال تأیید باز می‌شود. */
  startPaymentFlow() {
    const request = this.request();
    if (!request) return;
    if (request.draftDocumentUrl && !request.draftApprovedAt) {
      this.openDraftConfirm();
      return;
    }
    this.announceCourtFeePayment();
  }

  openDraftConfirm() {
    this.draftReturnMode.set(false);
    this.draftReturnReason.set('');
    this.draftConfirmOpen.set(true);
  }

  closeDraftConfirm() {
    if (this.draftApproving() || this.draftReturning()) return;
    this.draftConfirmOpen.set(false);
    this.draftReturnMode.set(false);
    this.draftReturnReason.set('');
  }

  toggleDraftCheck(index: number) {
    this.draftChecks.update((checks) => checks.map((checked, i) => (i === index ? !checked : checked)));
  }

  confirmDraft() {
    const request = this.request();
    if (!request || this.draftApproving()) return;
    if (!this.allDraftChecked()) {
      this.toast.error('برای تأیید، همهٔ موارد را تیک بزنید.');
      return;
    }

    this.draftApproving.set(true);
    this.api.approveDraft(request.id).subscribe({
      next: (detail) => {
        this.draftApproving.set(false);
        this.draftConfirmOpen.set(false);
        this.draftChecks.set([false, false, false, false]);
        this.request.set(detail);
        this.changed.emit(detail);
        this.toast.success('پیش‌نویس تأیید شد؛ اکنون می‌توانید پرداخت هزینه دادرسی را انجام دهید.');
      },
      error: (error) => {
        this.draftApproving.set(false);
        this.toast.error(error?.error?.message ?? 'تأیید پیش‌نویس انجام نشد.');
      },
    });
  }

  startDraftReturn() {
    this.draftReturnMode.set(true);
  }

  submitDraftReturn() {
    const request = this.request();
    if (!request || this.draftReturning()) return;
    const reason = this.draftReturnReason().trim();
    if (!reason) {
      this.toast.error('دلیل بازگشت پیش‌نویس را بنویسید.');
      return;
    }

    this.draftReturning.set(true);
    this.api
      .createRequestTicket(request.id, {
        category: 'اصلاح اطلاعات درخواست',
        subject: 'بازگشت پیش‌نویس برای اصلاح',
        description:
          `پیش‌نویس ارسال‌شده را تأیید نکردم و نیاز به اصلاح دارد.\n` +
          `دلیل: ${reason}`,
        attachmentIds: [],
      })
      .subscribe({
        next: (updated) => {
          this.draftReturning.set(false);
          this.draftConfirmOpen.set(false);
          this.draftReturnMode.set(false);
          this.draftReturnReason.set('');
          this.request.set(updated);
          this.changed.emit(updated);
          this.toast.success('درخواست بازگشت پیش‌نویس به‌صورت تیکت برای مدیر دفتر ارسال شد.');
        },
        error: (error) => {
          this.draftReturning.set(false);
          this.toast.error(error?.error?.message ?? 'ارسال تیکت بازگشت پیش‌نویس انجام نشد.');
        },
      });
  }

  /** شهروند پرداخت هزینه دادرسی را اعلام می‌کند؛ تیکت ثبت و پرونده برای امضا آماده می‌شود. */
  announceCourtFeePayment() {
    const request = this.request();
    if (!request || this.paymentAnnouncing()) return;
    if (request.draftDocumentUrl && !request.draftApprovedAt) {
      this.openDraftConfirm();
      return;
    }
    if (this.paymentAnnounced()) {
      this.toast.info('پرداخت شما قبلاً اعلام شده است.');
      return;
    }

    this.paymentAnnouncing.set(true);
    this.api.announceCourtFeePayment(request.id).subscribe({
      next: (updated) => {
        this.paymentAnnouncing.set(false);
        this.request.set(updated);
        this.changed.emit(updated);
        this.toast.success('پرداخت شما ثبت شد و پرونده برای امضا آماده است.');
      },
      error: (error) => {
        this.paymentAnnouncing.set(false);
        this.toast.error(error?.error?.message ?? 'اعلام پرداخت انجام نشد.');
      },
    });
  }

  archive() {
    const id = this.request()?.id;
    if (!id || this.busy()) return;
    this.busy.set(true);
    this.api.archiveRequest(id).subscribe({
      next: (detail) => this.afterManagerAction(detail, 'درخواست آرشیو شد.'),
      error: (error) => this.failManagerAction(error, 'آرشیو درخواست انجام نشد.'),
    });
  }

  private afterManagerAction(detail: RequestDetail, message: string) {
    this.busy.set(false);
    this.request.set(detail);
    this.sakhaCode.set(detail.sakhaTrackingCode ?? '');
    this.sakhaPaymentCode.set(detail.courtFeePaymentCode ?? '');
    this.sakhaDescription.set(detail.reviewNote ?? '');
    this.closeManagerModal();
    this.changed.emit(detail);
    this.loadOfficeTickets();
    this.toast.success(message);
  }

  private failManagerAction(error: { error?: { message?: string } }, message: string) {
    this.busy.set(false);
    this.toast.error(error?.error?.message ?? message);
  }

  pay() {
    const request = this.request();
    if (!request) return;

    const mode = this.dispatchMode();
    if (mode !== 'Auto' && !this.selectedOfficeId()) {
      this.toast.error('دفتر قضایی مقصد را انتخاب کنید.');
      return;
    }

    const method = this.paymentMethod();
    if (method === 'Wallet' && !this.walletEnough()) {
      this.toast.error('موجودی کیف پول کافی نیست؛ ابتدا موجودی را افزایش دهید یا پرداخت مستقیم را انتخاب کنید.');
      return;
    }

    this.submitting.set(true);
    this.api
      .pay(request.id, {
        dispatchMode: mode,
        officeId: mode === 'Auto' ? null : this.selectedOfficeId(),
        isUrgent: this.isUrgent(),
        paymentMethod: method,
      })
      .subscribe({
        next: (updated) => {
          this.request.set(updated);
          this.submitting.set(false);
          this.changed.emit(updated);
          this.loadWallet();
          this.toast.success(
            updated.targetOfficeName
              ? `پرداخت${method === 'Wallet' ? ' از کیف پول' : ''} انجام شد و درخواست برای دفتر «${updated.targetOfficeName}» ارسال شد.`
              : `پرداخت${method === 'Wallet' ? ' از کیف پول' : ''} با موفقیت انجام شد و درخواست به دفاتر قضایی ارسال شد.`,
          );
        },
        error: (error) => {
          this.submitting.set(false);
          if (method === 'Wallet') this.loadWallet();
          this.toast.error(error?.error?.message ?? 'پرداخت انجام نشد.');
        },
      });
  }

  toggleUrgent(event: Event) {
    this.isUrgent.set((event.target as HTMLInputElement).checked);
  }

  setDispatchMode(mode: 'Auto' | 'List' | 'Qr') {
    this.dispatchMode.set(mode);
    if (mode !== 'Auto') this.loadOffices();
  }

  openListPicker() {
    this.dispatchMode.set('List');
    this.openOfficePicker();
  }

  openQrPicker() {
    if (this.qrOpen()) return;
    this.setDispatchMode('Qr');
    void this.openQrScanner();
  }

  openOfficePicker() {
    this.loadOffices();
    this.officeQuery.set('');
    this.openProvince.set(this.defaultProvince());
    this.officePickerOpen.set(true);
  }

  isProvinceOpen(name: string) {
    if (this.officeQuery().trim()) return true;
    return this.openProvince() === name;
  }

  toggleProvince(name: string) {
    this.openProvince.update((current) => (current === name ? null : name));
  }

  private defaultProvince(): string | null {
    const selected = this.selectedOffice();
    if (selected) return selected.provinceName?.trim() || null;
    return this.offices()[0]?.provinceName?.trim() || null;
  }

  closeOfficePicker() {
    this.officePickerOpen.set(false);
  }

  pickOffice(id: string) {
    this.selectedOfficeId.set(id);
    this.officePickerOpen.set(false);
  }

  clearOffice() {
    this.selectedOfficeId.set(null);
  }

  private loadOffices() {
    if (this.offices().length || this.officesLoading()) return;
    this.officesLoading.set(true);
    this.api.activeOffices().subscribe({
      next: (list) => {
        this.offices.set(list);
        this.officesLoading.set(false);
        if (!this.openProvince()) {
          this.openProvince.set(this.defaultProvince());
        }
      },
      error: () => {
        this.officesLoading.set(false);
        this.toast.error('دریافت فهرست دفاتر قضایی انجام نشد.');
      },
    });
  }

  async openQrScanner() {
    this.loadOffices();
    this.qrError.set('');
    this.qrHint.set('');
    this.qrOpen.set(true);
    await this.startQrCamera();
  }

  async startQrCamera() {
    if (this.qrStarting()) return;

    this.qrError.set('');
    this.qrHint.set('');
    this.qrStarting.set(true);

    const video = await this.waitForQrVideo();
    if (!this.qrOpen()) return;
    if (!video) {
      this.qrStarting.set(false);
      this.qrError.set('نمایش تصویر دوربین در این صفحه ممکن نشد؛ صفحه را دوباره باز کنید یا شناسهٔ دفتر را دستی وارد کنید.');
      return;
    }

    if (!navigator.mediaDevices?.getUserMedia) {
      this.qrStarting.set(false);
      this.qrError.set('این مرورگر به دوربین دسترسی نمی‌دهد. آدرس سامانه باید https یا localhost باشد و از مرورگر به‌روز استفاده کنید.');
      return;
    }

    const permission = await this.cameraPermission();
    if (permission === 'denied') {
      this.qrStarting.set(false);
      this.qrError.set('دسترسی دوربین برای این سایت مسدود شده است. روی آیکن دوربین یا قفل کنار آدرس سایت بزنید، «دوربین» را روی «اجازه» بگذارید و صفحه را دوباره بارگذاری کنید.');
      return;
    }

    const cameraCount = await this.cameraCount();
    if (cameraCount === 0) {
      this.qrStarting.set(false);
      this.qrError.set('هیچ دوربینی روی این دستگاه شناسایی نشد. روشن بودن دوربین لپ‌تاپ و اجازهٔ دوربین در تنظیمات ویندوز را بررسی کنید.');
      return;
    }

    this.qrHint.set('اگر مرورگر پنجرهٔ اجازهٔ دوربین نشان داد، «Allow / اجازه» را انتخاب کنید.');

    const slowTimer = setTimeout(() => {
      if (this.qrStarting()) {
        this.qrHint.set('اگر پنجرهٔ اجازه را نمی‌بینید، از آیکن دوربین کنار آدرس سایت اجازه بدهید و دوباره تلاش کنید.');
      }
    }, 8000);

    const attempts: MediaStreamConstraints[] = [
      { video: { facingMode: { ideal: 'environment' } } },
      { video: true },
    ];

    let lastError: unknown = null;
    for (const constraints of attempts) {
      try {
        const stream = await navigator.mediaDevices.getUserMedia(constraints);
        clearTimeout(slowTimer);
        if (!this.qrOpen()) {
          stream.getTracks().forEach((track) => track.stop());
          return;
        }
        this.qrStream = stream;
        video.srcObject = stream;
        await video.play().catch(() => undefined);
        this.qrStarting.set(false);
        this.qrHint.set('');
        this.startQrLoop(video);
        return;
      } catch (error) {
        lastError = error;
        this.stopQrStream();
      }
    }

    clearTimeout(slowTimer);
    this.qrStarting.set(false);
    this.qrHint.set('');
    this.qrError.set(this.qrCameraError(lastError));
  }

  closeQrScanner() {
    this.qrOpen.set(false);
    this.qrStarting.set(false);
    this.qrHint.set('');
    this.stopQrStream();
  }

  openListFromQr() {
    this.closeQrScanner();
    this.openListPicker();
  }

  private async waitForQrVideo(): Promise<HTMLVideoElement | null> {
    for (let attempt = 0; attempt < 40; attempt += 1) {
      const element = this.qrVideo()?.nativeElement;
      if (element) return element;
      await new Promise((resolve) => setTimeout(resolve, 50));
    }
    return null;
  }

  private stopQrStream() {
    this.qrStream?.getTracks().forEach((track) => track.stop());
    this.qrStream = null;
  }

  private async cameraPermission(): Promise<PermissionState | null> {
    try {
      const status = await navigator.permissions.query({ name: 'camera' as PermissionName });
      return status.state;
    } catch {
      return null;
    }
  }

  private async cameraCount(): Promise<number> {
    try {
      const devices = await navigator.mediaDevices.enumerateDevices();
      return devices.filter((device) => device.kind === 'videoinput').length;
    } catch {
      return -1;
    }
  }

  private qrCameraError(error: unknown): string {
    const name = (error as { name?: string } | null)?.name ?? '';
    switch (name) {
      case 'NotAllowedError':
      case 'PermissionDeniedError':
      case 'SecurityError':
        return 'اجازهٔ دسترسی به دوربین داده نشده است. از آیکن دوربین یا قفل کنار آدرس سایت، دسترسی دوربین را «اجازه» کنید و دوباره تلاش کنید.';
      case 'NotFoundError':
      case 'DevicesNotFoundError':
      case 'OverconstrainedError':
        return 'دوربینی روی این دستگاه پیدا نشد یا در دسترس نیست.';
      case 'NotReadableError':
      case 'TrackStartError':
      case 'AbortError':
        return 'دوربین در اختیار برنامهٔ دیگری است؛ آن برنامه را ببندید و دوباره تلاش کنید.';
      default:
        return 'روشن کردن دوربین ممکن نشد؛ شناسه، کد یا شمارهٔ همراه دفتر را دستی وارد کنید.';
    }
  }

  submitQrText(value: string) {
    const text = value.trim();
    if (!text) return;
    if (!this.applyQrValue(text)) {
      this.qrError.set('این مقدار با هیچ دفتر فعالی مطابقت نداشت.');
    }
  }

  private startQrLoop(video: HTMLVideoElement) {
    const Detector = (window as any).BarcodeDetector;
    if (Detector) {
      const detector = new Detector({ formats: ['qr_code'] });
      const tick = async () => {
        if (!this.qrOpen()) return;
        try {
          const codes = await detector.detect(video);
          const raw = codes?.[0]?.rawValue as string | undefined;
          if (raw && this.applyQrValue(raw)) return;
        } catch {
          // فریم بعدی را امتحان می‌کنیم.
        }
        setTimeout(tick, 300);
      };
      void tick();
      return;
    }

    void this.startCanvasQrLoop(video);
  }

  private async startCanvasQrLoop(video: HTMLVideoElement) {
    let decode:
      | ((data: Uint8ClampedArray, width: number, height: number) => { data: string } | null)
      | null = null;

    try {
      const module = await import('jsqr');
      const jsQR = module.default;
      decode = (data, width, height) => jsQR(data, width, height);
    } catch {
      this.qrError.set('اسکن QR در این مرورگر پشتیبانی نمی‌شود؛ شناسه، کد یا شمارهٔ همراه دفتر را دستی وارد کنید.');
      return;
    }

    const canvas = document.createElement('canvas');
    const context = canvas.getContext('2d', { willReadFrequently: true });
    if (!context) {
      this.qrError.set('پردازش تصویر دوربین در این مرورگر ممکن نشد؛ شناسهٔ دفتر را دستی وارد کنید.');
      return;
    }

    const tick = () => {
      if (!this.qrOpen()) return;
      if (video.readyState >= 2 && video.videoWidth && video.videoHeight) {
        canvas.width = video.videoWidth;
        canvas.height = video.videoHeight;
        context.drawImage(video, 0, 0, canvas.width, canvas.height);
        const image = context.getImageData(0, 0, canvas.width, canvas.height);
        const result = decode!(image.data, image.width, image.height);
        if (result?.data && this.applyQrValue(result.data)) return;
      }
      setTimeout(tick, 300);
    };
    tick();
  }

  private applyQrValue(raw: string): boolean {
    const text = raw.trim();
    const guid = text.match(
      /[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/i,
    )?.[0];
    const digits = text.replace(/\D/g, '');

    const office = this.offices().find(
      (item) =>
        (guid && item.id.toLowerCase() === guid.toLowerCase()) ||
        (digits.length === 4 && !!item.officeCode && item.officeCode === digits) ||
        (digits.length >= 10 &&
          !!item.mobile &&
          item.mobile.replace(/\D/g, '') === digits),
    );

    if (!office) return false;

    this.selectedOfficeId.set(office.id);
    this.dispatchMode.set('Qr');
    this.closeQrScanner();
    this.toast.success(`دفتر «${office.name}» انتخاب شد.`);
    return true;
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
    if (kind === 'Ekharnameh') return 'مخاطب';
    return 'طرف مقابل';
  }

  stepState(index: number) {    const request = this.request();
    if (!request) return 'todo';
    if (request.status === 'Rejected' && index === this.activeStep()) return 'danger';
    if (index < this.activeStep()) return 'done';
    if (index === this.activeStep()) return 'current';
    return 'todo';
  }

  private stripHtml(html: string): string {
    const holder = document.createElement('div');
    holder.innerHTML = html;
    return (holder.textContent ?? '').replace(/\u00a0/g, ' ').trim();
  }

  downloadFinal() {
    const request = this.request();
    if (!request) return;
    const content = [
      `سند نهایی ${request.kindLabel}`,
      `کد رهگیری: ${request.trackingCode}`,
      `درخواست‌دهنده: ${request.citizen.fullName}`,
      `موضوع: ${request.subject ?? '-'}`,
      `متن: ${request.content ? this.stripHtml(request.content) : '-'}`,
      `مبلغ: ${request.amount.toLocaleString('fa-IR')} تومان`,
      'هزینه دادرسی: طبق محاسبه سامانه دادگستری',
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

  /** فقط در وضعیت‌هایی که شهروند باید اقدام مشخصی انجام دهد کارت «اقدام این مرحله» نمایش داده می‌شود؛
   * در مراحل بررسی دفتر و انتظار در استخر، کارت وضعیت ساعت شنی نمایش داده می‌شود. */
  citizenHasStageAction(status: string): boolean {
    return (
      status === 'Draft' ||
      status === 'AwaitingPayment' ||
      status === 'AwaitingCourtFee' ||
      status === 'AwaitingSignature' ||
      status === 'PaymentConfirmed' ||
      status === 'Completed' ||
      status === 'Rejected' ||
      status === 'NeedsRevision'
    );
  }

  setTab(tab: Tab) {
    this.tab.set(tab);
  }

  selectManagerStage(stage: number) {
    if (stage <= this.managerCurrentStage()) {
      this.managerStage.set(stage);
      this.managerStepsOpen.set(false);
    }
  }

  copyTracking() {
    const code = this.request()?.trackingCode;
    if (!code) return;
    void navigator.clipboard?.writeText(code);
    this.toast.success('کد رهگیری کپی شد.');
  }
}
