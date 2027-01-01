import { Component, DestroyRef, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { FileSaveService } from '../../core/file-save.service';
import {
  Attachment,
  Contact,
  Lookups,
  RequestAgent,
  RequestDetail,
  RequestKind,
  RequestPartyTypeKind,
  SaveAgent,
  SaveClaim,
  SaveComplaintSubject,
  SaveParty,
  SaveRequestDetails,
} from '../../core/models';
import { KIND_LABEL, REQUEST_KINDS } from '../../core/request-kinds';
import {
  CASE_CATEGORIES,
  CASE_LOOKUP_MODES,
  CLAIM_COST_TYPES,
  COURT_SUGGESTIONS,
  CRIME_SUBJECTS,
  LAYEH_SUBJECTS,
  PARTY_TYPES,
  POLICE_SUGGESTIONS,
  hasCaseInfo,
  hasParties,
} from '../../core/reference-lookups';
import { jalaliInputToIso, isoToJalaliInput, toPersianDigits } from '../../core/jalali';
import { ToastService } from '../../core/toast.service';
import { ContactModalComponent } from '../../shared/contact-modal.component';
import { IconComponent } from '../../shared/icon.component';
import { SimpleEditorComponent } from '../../shared/simple-editor.component';
import { FaNumberPipe } from '../../shared/pipes';
import { RequestPdfComponent } from '../../shared/request-pdf.component';
import { RequestDetailComponent } from '../request-detail/request-detail.component';

export interface PartyDraft {
  role: 'Defendant' | 'Witness';
  type: RequestPartyTypeKind;
  /** در شکوائیه، طرف مقابل می‌تواند «مجهول الهویه» باشد. */
  unknownIdentity: boolean;
  firstName: string;
  lastName: string;
  companyName: string;
  nationalCode: string;
  legalId: string;
  registrationNumber: string;
  registrationDate: string;
  gender: string;
  birthDate: string;
  fatherName: string;
  job: string;
  mobile: string;
  provinceId: number | null;
  cityId: number | null;
  address: string;
  repFirstName: string;
  repLastName: string;
  repNationalCode: string;
  repGender: string;
  repBirthDate: string;
  repFatherName: string;
  repMobile: string;
  repAddress: string;
}

export interface ClaimDraft {
  subject: string;
  description: string;
  /** خواسته موضوع مالی دارد. */
  isFinancial: boolean;
  /** خواسته موضوع ملکی دارد. */
  isProperty: boolean;
  costType: 'Fixed' | 'RealEstate' | 'Movable' | 'None';
  amount: number | null;
  /** عنوان منضمات اجباری خواسته (در مرحلهٔ ضمائم بارگذاری می‌شوند). */
  documents: string[];
}

export interface ComplaintDraft {
  subject: string;
  crimeDate: string;
  provinceId: number | null;
  cityId: number | null;
  place: string;
  financialLoss: number | null;
}

/** خواهانِ سند (شخص حقیقی احراز‌شده یا شخص حقوقی). */
export interface PlaintiffDraft {
  /** کلید یکتا: کد ملی شخص حقیقی یا شناسه ملی شخص حقوقی. */
  key: string;
  nationalCode: string;
  firstName: string;
  lastName: string;
  companyName: string;
  legalId: string;
  registrationNumber: string;
  fullName: string;
  mobile: string;
  isSelf: boolean;
  type: RequestPartyTypeKind;
}

/** وکیل، نماینده یا قیمِ سند. */
export interface AgentDraft {
  role: 'Lawyer' | 'Representative' | 'Guardian';
  firstName: string;
  lastName: string;
  job: string;
  nationalCode: string;
  mobile: string;
  licenseNumber: string;
  relation: string;
  forAllPlaintiffs: boolean;
  plaintiffNationalCodes: string[];
}

/** مدرک اجباری هر سند، وکیل/نماینده/قیم یا هر خواسته در مرحلهٔ ضمائم. */
export interface RequiredDocSlot {
  key: string;
  group: 'kind' | 'advisor' | 'agent' | 'claim';
  role?: AgentDraft['role'];
  roleLabel: string;
  title: string;
  attachment: Attachment | null;
}

/** موردی که برای تکمیل اطلاعات اجباری پیش از پرداخت باید اصلاح شود. */
export interface ReadinessIssue {
  message: string;
  step: number;
  view?: 'parties' | 'lawyer' | 'representative' | 'guardian' | 'content';
  focusAttachments?: boolean;
}

function emptyAgent(role: AgentDraft['role']): AgentDraft {
  return {
    role,
    firstName: '',
    lastName: '',
    job: '',
    nationalCode: '',
    mobile: '',
    licenseNumber: '',
    relation: '',
    forAllPlaintiffs: true,
    plaintiffNationalCodes: [],
  };
}

function emptyParty(role: 'Defendant' | 'Witness'): PartyDraft {
  return {
    role,
    type: 'NaturalIranian',
    unknownIdentity: false,
    firstName: '',
    lastName: '',
    companyName: '',
    nationalCode: '',
    legalId: '',
    registrationNumber: '',
    registrationDate: '',
    gender: '',
    birthDate: '',
    fatherName: '',
    job: '',
    mobile: '',
    provinceId: null,
    cityId: null,
    address: '',
    repFirstName: '',
    repLastName: '',
    repNationalCode: '',
    repGender: '',
    repBirthDate: '',
    repFatherName: '',
    repMobile: '',
    repAddress: '',
  };
}

@Component({
  selector: 'app-request-wizard',
  imports: [ReactiveFormsModule, ContactModalComponent, IconComponent, FaNumberPipe, RequestDetailComponent, SimpleEditorComponent, RequestPdfComponent],
  templateUrl: './request-wizard.component.html',
  styleUrl: './request-wizard.component.scss',
})
export class RequestWizardComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly fileSave = inject(FileSaveService);
  private readonly destroyRef = inject(DestroyRef);
  readonly auth = inject(AuthService);

  readonly kind = signal<RequestKind>('Ekharnameh');
  readonly step = signal(1);
  readonly mapOpen = signal(true);
  readonly detailRef = viewChild(RequestDetailComponent);
  readonly focusAttachments = signal(false);
  /** دو زیرمرحلهٔ «ضمائم»: ثبت مطلع و گواه، سپس فایل‌های پیوست. */
  readonly stage2View = signal<'witnesses' | 'files'>('witnesses');
  readonly stageBoxes = [
    { n: 1, title: 'ثبت اطلاعات درخواست', icon: 'clipboard', hint: 'اسناد، خواهان‌ها، طرف مقابل، وکیل، نماینده، قیم و شرح', steps: [1, 2, 3] },
    { n: 2, title: 'ضمائم', icon: 'paperclip', hint: 'ثبت مطلع و گواه، سپس بارگذاری فایل‌های پیوست', steps: [3], focus: 'attachments' },
    { n: 3, title: 'جزئیات و پیش‌نمایش', icon: 'eye', hint: 'بازبینی اطلاعات پیش از پرداخت', steps: [4] },
    { n: 4, title: 'پرداخت جهت ارسال', icon: 'credit-card', hint: 'ارسال به دفاتر قضایی', steps: [5] },
    { n: 5, title: 'بررسی دفتر', icon: 'building', hint: 'پذیرش و بررسی دفتر قضایی', steps: [6] },
    { n: 6, title: 'پرداخت هزینه دادرسی', icon: 'wallet', hint: 'شناسه پرداخت در سامانه آپ', steps: [7] },
    { n: 7, title: 'امضا', icon: 'file-signature', hint: 'پیامک و مهلت ۲ دقیقه', steps: [8] },
    { n: 8, title: 'سند نهایی', icon: 'archive', hint: 'دریافت و دانلود سند', steps: [9] },
  ];
  readonly requestId = signal<string | null>(null);
  readonly request = signal<RequestDetail | null>(null);
  readonly lookups = signal<Lookups | null>(null);
  readonly allContacts = signal<Contact[]>([]);
  readonly selectedIds = signal<string[]>([]);
  readonly attachments = signal<Attachment[]>([]);
  readonly loading = signal(true);
  /** تا کامل‌شدن اولین بارگذاری، فرم رندر نمی‌شود تا مرحلهٔ درست مستقیم باز شود. */
  readonly booting = signal(true);
  private bootedId: string | null = null;
  /** شمارندهٔ بارگذاری درخواست؛ پاسخ‌های قدیمی با آن نادیده گرفته می‌شوند. */
  private loadSeq = 0;
  readonly saving = signal(false);
  readonly uploading = signal(false);
  readonly uploadingDoc = signal(false);
  readonly lawyerDocName = signal('');
  readonly representativeDocName = signal('');
  readonly showTip = signal(true);
  readonly contactModalOpen = signal(false);
  readonly contactIndex = signal(1);
  readonly dropdownOpen = signal(false);
  readonly attachmentModalOpen = signal(false);
  readonly attachmentTitle = signal('');
  readonly attachmentFileName = signal('');
  readonly imagePreview = signal<{ title: string; url: string; fileName: string } | null>(null);
  private attachmentFile: File | null = null;
  readonly step1Submitted = signal(false);
  readonly step3Submitted = signal(false);

  //جدا: گام‌های اختصاصی هر خدمت
  readonly parties = signal<PartyDraft[]>([]);
  readonly claims = signal<ClaimDraft[]>([]);
  readonly complaintSubjects = signal<ComplaintDraft[]>([]);

  /** موضوع‌های انتخاب‌شدهٔ سند؛ در گام اول «اسناد» و به‌صورت چندگانه ثبت می‌شوند. */
  readonly subjects = signal<string[]>([]);
  readonly partyModalOpen = signal(false);
  readonly partyEditIndex = signal<number | null>(null);
  readonly claimModalOpen = signal(false);
  readonly claimEditIndex = signal<number | null>(null);
  /** عنوان منضمات اجباری خواسته‌ای که در مودال باز است. */
  readonly claimDocuments = signal<string[]>([]);
  readonly complaintModalOpen = signal(false);
  readonly complaintEditIndex = signal<number | null>(null);
  readonly step2Selected = signal(false);
  readonly step3View = signal<'parties' | 'lawyer' | 'representative' | 'guardian' | 'content'>('content');

  // انتخاب‌های گام اول: «خودم» همیشه تیک‌خورده و اجباری است؛ وکیل/نماینده/قیم یا سرپرست اختیاری‌اند
  readonly applicantSelf = signal(true);
  readonly applicantLawyer = signal(false);
  readonly applicantRepresentative = signal(false);
  readonly applicantGuardian = signal(false);

  // مرحلهٔ وکیل/نماینده/قیم
  readonly agents = signal<AgentDraft[]>([]);
  readonly agentModalOpen = signal(false);
  readonly agentEditTarget = signal<AgentDraft | null>(null);

  readonly agentForm = this.fb.nonNullable.group({
    role: ['Lawyer' as AgentDraft['role']],
    firstName: [''],
    lastName: [''],
    job: [''],
    nationalCode: [''],
    mobile: [''],
    licenseNumber: [''],
    relation: [''],
    forAllPlaintiffs: [true],
    plaintiffNationalCodes: this.fb.nonNullable.control<string[]>([]),
  });


  // مرحلهٔ ۲: خواهان‌ها (شهروند ثبت‌نام‌شده و احراز‌شده)
  readonly plaintiffs = signal<PlaintiffDraft[]>([]);
  readonly plaintiffModalOpen = signal(false);
  readonly plaintiffSearching = signal(false);
  readonly plaintiffError = signal('');

  /** مخاطبین ذخیره‌شدهٔ دارای کد ملی که نه خواهان‌اند و نه خوانده. */
  readonly contactPlaintiffs = computed(() => {
    const plaintiffs = new Set(this.plaintiffs().map((p) => p.nationalCode).filter(Boolean));
    const defendants = this.partyKeys('Defendant');
    return this.allContacts().filter((c) => {
      const key = c.nationalCode;
      if (!key) return false;
      return !plaintiffs.has(key) && !defendants.has(key);
    });
  });

  /** مخاطبین قابل انتخاب به‌عنوان طرف مقابل (نه خواهان، نه طرف مقابلِ تکراری). */
  readonly contactParties = computed(() => {
    const plaintiffs = new Set(this.plaintiffs().map((p) => p.nationalCode).filter(Boolean));
    const defendants = this.partyKeys('Defendant');
    return this.allContacts().filter((c) => {
      const key = this.contactKey(c);
      if (!key) return true;
      return !plaintiffs.has(key) && !defendants.has(key);
    });
  });

  readonly plaintiffForm = this.fb.nonNullable.group({
    type: ['NaturalIranian' as RequestPartyTypeKind],
    nationalCode: [''],
    companyName: [''],
    legalId: [''],
    registrationNumber: [''],
  });

  // مرحلهٔ ۱: همان سندی که از منو انتخاب شده؛ عنوان سند دقیقاً نام آیتم منو است.
  readonly documentTitles: Record<RequestKind, string> = {
    Dadkhast: 'دادخواست بدوی',
    Shekvaieh: 'شکوائیه',
    Layeh: 'ارسال لایحه',
    Ekharnameh: 'اظهارنامه',
  };

  readonly documentTitle = computed(() => this.documentTitles[this.kind()] ?? this.kindLabel());

  readonly documentHint = computed(() => {
    switch (this.kind()) {
      case 'Dadkhast':
        return 'می‌توانید چند خواسته (مطالبه وجه، تأمین دلیل و هر خواستهٔ دیگر) برای این دادخواست ثبت کنید.';
      case 'Shekvaieh':
        return 'می‌توانید چند موضوع شکایت برای این شکوائیه ثبت کنید.';
      case 'Layeh':
        return 'موضوع و متن این لایحه در مراحل بعد وارد می‌شود.';
      default:
        return 'موضوع و متن این اظهارنامه در مراحل بعد وارد می‌شود.';
    }
  });

  readonly partyForm = this.fb.nonNullable.group({
    role: ['Defendant'],
    type: ['NaturalIranian'],
    unknownIdentity: [false],
    firstName: [''],
    lastName: [''],
    companyName: [''],
    nationalCode: [''],
    legalId: [''],
    registrationNumber: [''],
    registrationDate: [''],
    gender: [''],
    birthDate: [''],
    fatherName: [''],
    job: [''],
    mobile: [''],
    provinceId: [null as number | null],
    cityId: [null as number | null],
    address: [''],
    repFirstName: [''],
    repLastName: [''],
    repNationalCode: [''],
    repGender: [''],
    repBirthDate: [''],
    repFatherName: [''],
    repMobile: [''],
    repAddress: [''],
  });

  readonly claimForm = this.fb.nonNullable.group({
    subject: [''],
    description: [''],
    costType: ['Fixed'],
    amount: [null as number | null],
  });

  /** تیک «موضوع مالی است»؛ از تعریف موضوع در پنل مدیریت می‌آید. */
  readonly claimIsFinancial = signal(true);
  /** تیک «موضوع ملکی است»؛ از تعریف موضوع در پنل مدیریت می‌آید. */
  readonly claimIsProperty = signal(false);

  /** گزینه‌های «نوع هزینه» بر اساس نوع موضوع خواسته (مالی / ملکی). */
  readonly claimCostTypeOptions = computed(() =>
    this.claimCostOptionsFor(this.claimIsFinancial(), this.claimIsProperty()),
  );

  private claimCostOptionsFor(financial: boolean, property: boolean) {
    if (financial && property) return CLAIM_COST_TYPES;
    if (financial) return CLAIM_COST_TYPES.filter((type) => type.value !== 'RealEstate');
    if (property) return CLAIM_COST_TYPES.filter((type) => type.value === 'RealEstate');
    return [];
  }

  readonly complaintForm = this.fb.nonNullable.group({
    subject: [''],
    crimeDate: [''],
    provinceId: [null as number | null],
    cityId: [null as number | null],
    place: [''],
    financialLoss: [null as number | null],
  });

  readonly caseForm = this.fb.nonNullable.group({
    lookupMode: ['FileNumber'],
    caseNumber: [''],
    caseSubRow: [''],
    archiveNumber: [''],
    category: [''],
    provinceId: [null as number | null],
    cityId: [null as number | null],
    courtName: [''],
    policeProvinceId: [null as number | null],
    policeCityId: [null as number | null],
    policeStation: [''],
  });

  readonly caseValue = toSignal(this.caseForm.valueChanges, {
    initialValue: this.caseForm.getRawValue(),
  });

  readonly caseCities = computed(() => {
    const id = this.caseValue().provinceId;
    return this.lookups()?.provinces.find((p) => p.id === id)?.cities ?? [];
  });

  readonly casePoliceCities = computed(() => {
    const id = this.caseValue().policeProvinceId;
    return this.lookups()?.provinces.find((p) => p.id === id)?.cities ?? [];
  });

  readonly caseLookupMode = computed(() => this.caseValue().lookupMode);

  readonly partyValue = toSignal(this.partyForm.valueChanges, {
    initialValue: this.partyForm.getRawValue(),
  });

  /** تیک «مجهول الهویه» فقط برای مشتکی‌عنه در شکوائیه. */
  readonly unknownIdentity = computed(() => this.partyValue().unknownIdentity);

  readonly partyCities = computed(() => {
    const id = this.partyValue().provinceId;
    return this.lookups()?.provinces.find((p) => p.id === id)?.cities ?? [];
  });

  readonly complaintValue = toSignal(this.complaintForm.valueChanges, {
    initialValue: this.complaintForm.getRawValue(),
  });

  readonly complaintCities = computed(() => {
    const id = this.complaintValue().provinceId;
    return this.lookups()?.provinces.find((p) => p.id === id)?.cities ?? [];
  });

  readonly partyTypes = PARTY_TYPES;
  /** موضوعات خواستهٔ همین سند از پنل مدیریت (فقط موارد فعال و مرتبط با نوع سند). */
  readonly claimSubjects = computed(() => {
    const kind = this.kind();
    return (this.lookups()?.claimSubjects ?? []).filter((subject) => subject.kinds.includes(kind));
  });
  readonly crimeSubjects = CRIME_SUBJECTS;
  readonly caseCategories = CASE_CATEGORIES;
  readonly caseLookupModes = CASE_LOOKUP_MODES;
  readonly courtSuggestions = COURT_SUGGESTIONS;
  readonly policeSuggestions = POLICE_SUGGESTIONS;

  readonly kindHasParties = computed(() => hasParties(this.kind()));
  readonly kindHasCaseInfo = computed(() => hasCaseInfo(this.kind()));
  /** خواسته فقط در دادخواست معنا دارد؛ در شکوائیه موضوع‌های شکایت ثبت می‌شود. */
  readonly kindHasClaims = computed(() => this.kind() === 'Dadkhast');

  /** نام گام خواهان/اظهارکننده بر اساس نوع سند. */
  readonly plaintiffLabel = computed(() => {
    switch (this.kind()) {
      case 'Shekvaieh':
        return 'شاکی‌ها';
      case 'Ekharnameh':
        return 'اظهارکننده';
      default:
        return 'خواهان‌ها';
    }
  });

  readonly plaintiffSingular = computed(() => {
    switch (this.kind()) {
      case 'Shekvaieh':
        return 'شاکی';
      case 'Ekharnameh':
        return 'اظهارکننده';
      default:
        return 'خواهان';
    }
  });

  /** نام طرف مقابل بر اساس نوع سند. */
  readonly defendantLabel = computed(() => {
    switch (this.kind()) {
      case 'Shekvaieh':
        return 'مشتکی‌عنه‌ها';
      case 'Ekharnameh':
        return 'مخاطب';
      default:
        return 'خوانده‌ها';
    }
  });

  readonly defendantSingular = computed(() => {
    switch (this.kind()) {
      case 'Shekvaieh':
        return 'مشتکی‌عنه';
      case 'Ekharnameh':
        return 'مخاطب';
      default:
        return 'خوانده';
    }
  });
  /** فهرست موضوع‌های مدیریتی؛ اگر برای این نوع سند موضوعی تعریف نشده باشد، فهرست پیش‌فرض استفاده می‌شود. */
  private adminSubjects(): string[] {
    return this.claimSubjects().map((subject) => subject.title);
  }

  readonly subjectOptions = computed(() => {
    const admin = this.adminSubjects();
    if (admin.length) return admin;

    switch (this.kind()) {
      case 'Layeh':
        return LAYEH_SUBJECTS;
      case 'Shekvaieh':
        return CRIME_SUBJECTS;
      default:
        return this.lookups()?.subjects.map((s) => s.title) ?? [];
    }
  });

  /** موضوع‌های مودال شکایت؛ اول از فهرست مدیریتی، بعد فهرست ثابت جرایم. */
  readonly complaintSubjectOptions = computed(() => {
    const admin = this.adminSubjects();
    return admin.length ? admin : CRIME_SUBJECTS;
  });

  readonly step2Title = computed(() => {
    switch (this.kind()) {
      case 'Ekharnameh':
        return 'اظهارکننده';
      case 'Layeh':
        return 'ارائه‌دهنده';
      default:
        return `${this.plaintiffLabel()} سند`;
    }
  });

  readonly step2Hint = computed(() => {
    switch (this.kind()) {
      case 'Ekharnameh':
        return 'اظهارکنندهٔ اظهارنامه را مشخص کنید؛ خودتان به‌صورت پیش‌فرض اضافه شده‌اید. مخاطب در گام بعد ثبت می‌شود.';
      case 'Layeh':
        return 'لایحه فقط ارائه‌دهنده دارد؛ خوانده و طرف مقابلی ثبت نمی‌شود.';
      default:
        return `${this.plaintiffLabel()} این سند را مشخص کنید؛ خودتان به‌صورت پیش‌فرض اضافه شده‌اید.`;
    }
  });

  readonly step3Title = computed(() => {
    switch (this.kind()) {
      case 'Dadkhast':
        return 'شرح دادخواست';
      case 'Shekvaieh':
        return 'شرح شکوائیه';
      case 'Layeh':
        return 'متن لایحه';
      default:
        return 'متن درخواست';
    }
  });

  readonly step3Hint = computed(() => {
    switch (this.kind()) {
      case 'Dadkhast':
        return 'متن کامل دادخواست را بنویسید.';
      case 'Shekvaieh':
        return 'متن کامل شکایت را بنویسید.';
      case 'Layeh':
        return 'متن لایحه را بنویسید.';
      default:
        return 'متن درخواست را وارد کنید.';
    }
  });

  readonly step3PartyTitle = computed(() => {
    switch (this.kind()) {
      case 'Layeh':
        return 'اطلاعات پرونده';
      case 'Ekharnameh':
        return 'مخاطب سند';
      default:
        return 'طرف مقابل سند';
    }
  });

  readonly step3PartyHint = computed(() => {
    switch (this.kind()) {
      case 'Layeh':
        return 'شمارهٔ پرونده و مرجع قضایی مرتبط با این لایحه را مشخص کنید. لایحه طرف مقابل ندارد.';
      case 'Dadkhast':
        return 'خوانده‌های این دادخواست را ثبت کنید؛ مطلع و گواه بعداً در بخش ضمائم اضافه می‌شود.';
      case 'Shekvaieh':
        return 'مشتکی‌عنه‌های این شکوائیه را ثبت کنید؛ مطلع و گواه بعداً در بخش ضمائم اضافه می‌شود.';
      case 'Ekharnameh':
        return 'مخاطب اظهارنامه (همان خوانده) را ثبت کنید؛ مطلع و گواه بعداً در بخش ضمائم اضافه می‌شود.';
      default:
        return 'این سند طرف مقابل ندارد.';
    }
  });

  /** نمای «طرف مقابل / اطلاعات پرونده» برای همهٔ اسناد لازم است (لایحه: اطلاعات پرونده، اظهارنامه: مخاطب). */
  readonly step3HasPartyView = computed(() => true);

  readonly lawyerAgents = computed(() => this.agents().filter((a) => a.role === 'Lawyer'));

  readonly representativeAgents = computed(() =>
    this.agents().filter((a) => a.role === 'Representative'),
  );

  readonly guardianAgents = computed(() => this.agents().filter((a) => a.role === 'Guardian'));

  /** فقط خواهان‌های حقوقی می‌توانند نماینده داشته باشند. */
  readonly legalPlaintiffs = computed(() =>
    this.plaintiffs().filter((p) => p.type === 'LegalIranian'),
  );

  /** هر مرحله فقط وقتی فعال است که گزینهٔ همان نقش تیک خورده باشد؛ «خودم» همیشه اجباری است. */
  readonly lawyerStepEnabled = computed(() => this.applicantLawyer());

  readonly representativeStepEnabled = computed(() => this.applicantRepresentative());

  readonly guardianStepEnabled = computed(() => this.applicantGuardian());

  /** نمایش مرحلهٔ نماینده هم‌جهت با انتخاب چک‌باکس «نماینده». */
  readonly hasRepresentativeStep = computed(() => this.representativeStepEnabled());

  private isStep3ViewEnabled(
    view: 'parties' | 'lawyer' | 'representative' | 'guardian' | 'content',
  ): boolean {
    if (view === 'lawyer') return this.lawyerStepEnabled();
    if (view === 'representative') return this.representativeStepEnabled();
    if (view === 'guardian') return this.guardianStepEnabled();
    return true;
  }

  /** اتصال وکیل/نماینده/قیم به خواهان‌ها فقط وقتی معنا دارد که خواهانی وجود داشته باشد. */
  readonly agentLinkToPlaintiffs = computed(() => this.plaintiffs().length > 0);

  /** گزینه‌های انتخاب خواهان در فرم وکیل/نماینده/قیم. */
  readonly agentPlaintiffOptions = computed(() =>
    this.agentForm.controls.role.value === 'Representative'
      ? this.legalPlaintiffs()
      : this.plaintiffs(),
  );

  /** برای هر وکیل/نماینده/قیم و هر منضم خواسته، یک مدرک با عنوان مشخص در ضمائم لازم است. */
  readonly requiredDocSlots = computed<RequiredDocSlot[]>(() => {
    const attachments = this.attachments();

    // مدرک اجباری خود سند: در لایحه، رای دادگاه.
    const kindSlots: RequiredDocSlot[] =
      this.kind() === 'Layeh'
        ? [
            {
              key: 'kind-layeh-judgment',
              group: 'kind',
              roleLabel: 'لایحه',
              title: 'رای دادگاه',
              attachment:
                attachments.find((item) => (item.title ?? '').trim() === 'رای دادگاه') ?? null,
            },
          ]
        : [];

    const agentSlots: RequiredDocSlot[] = this.agents().map((agent, index) => {
      const roleLabel =
        agent.role === 'Lawyer' ? 'وکیل' : agent.role === 'Representative' ? 'نماینده' : 'قیم';
      const prefix =
        agent.role === 'Lawyer'
          ? 'وکالت‌نامه وکیل'
          : agent.role === 'Representative'
            ? 'مدارک نمایندگی'
            : 'مدارک قیمومت';
      const name = `${agent.firstName} ${agent.lastName}`.trim();
      const title = name ? `${prefix} — ${name}` : prefix;
      const attachment =
        attachments.find((item) => (item.title ?? '').trim() === title) ?? null;
      return {
        key: `${agent.role}-${index}`,
        group: 'agent',
        role: agent.role,
        roleLabel,
        title,
        attachment,
      };
    });

    const claimSlots: RequiredDocSlot[] = this.claims().flatMap((claim, claimIndex) =>
      claim.documents.map((documentTitle, documentIndex) => {
        const title = `منضم خواسته ${toPersianDigits(claimIndex + 1)} — ${documentTitle}`;
        const attachment =
          attachments.find((item) => (item.title ?? '').trim() === title) ?? null;
        return {
          key: `claim-${claimIndex}-${documentIndex}`,
          group: 'claim',
          roleLabel: 'خواسته',
          title,
          attachment,
        };
      }),
    );

    const existingTitles = new Set(
      [...kindSlots, ...agentSlots, ...claimSlots].map((slot) => slot.title.trim()),
    );

    const advisorSlots: RequiredDocSlot[] = (this.request()?.requiredDocuments ?? [])
      .map((title) => (title ?? '').trim())
      .filter(
        (title, index, list) =>
          title.length > 0 && list.indexOf(title) === index && !existingTitles.has(title),
      )
      .map((title, index) => ({
        key: `advisor-${index}`,
        group: 'advisor' as const,
        roleLabel: this.kindLabel(),
        title,
        attachment:
          attachments.find((item) => (item.title ?? '').trim() === title) ?? null,
      }));

    return [...kindSlots, ...advisorSlots, ...agentSlots, ...claimSlots];
  });

  /** ضمائم عمومی (به‌جز مدارک اجباری وکیل/نماینده/قیم). */
  readonly generalAttachments = computed(() => {
    const requiredTitles = new Set(this.requiredDocSlots().map((slot) => slot.title));
    return this.attachments().filter((item) => !requiredTitles.has((item.title ?? '').trim()));
  });

  readonly maxContentLength = computed(() => (this.kind() === 'Layeh' ? 30000 : 10000));

  /** موضوع گام اول؛ اگر قبلاً در سند ذخیره شده باشد (مثل پیش‌نویس مشاور) کافی است. */
  private hasStageOneSubject(): boolean {
    if (this.subjects().length > 0) return true;
    const detail = this.request();
    const saved = (detail?.subject ?? this.contentForm.getRawValue().subject ?? '').trim();
    return saved.length > 0 && saved !== this.documentTitle();
  }

  /** همهٔ موارد اجباری از گام اول تا ضمائم؛ پیش از ورود به پیش‌نمایش و پرداخت باید خالی نباشند. */
  readonly readinessIssues = computed<ReadinessIssue[]>(() => {
    const issues: ReadinessIssue[] = [];
    const kind = this.kind();

    if (kind === 'Dadkhast' && !this.claims().length) {
      issues.push({ step: 1, message: 'حداقل یک خواسته برای دادخواست اضافه کنید.' });
    }
    if (kind === 'Shekvaieh' && !this.complaintSubjects().length) {
      issues.push({ step: 1, message: 'حداقل یک موضوع شکایت اضافه کنید.' });
    }
    if ((kind === 'Ekharnameh' || kind === 'Layeh') && !this.hasStageOneSubject()) {
      issues.push({ step: 1, message: 'حداقل یک موضوع برای سند انتخاب کنید.' });
    }

    if (kind !== 'Layeh' && !this.plaintiffs().length) {
      issues.push({ step: 2, message: `حداقل یک ${this.plaintiffSingular()} ثبت کنید.` });
    }

    if (this.applicantLawyer() && !this.lawyerAgents().length) {
      issues.push({
        step: 3,
        view: 'lawyer',
        message: 'چون گزینهٔ «وکیل» تیک خورده، حداقل یک وکیل ثبت کنید.',
      });
    }
    if (this.applicantRepresentative() && !this.representativeAgents().length) {
      issues.push({
        step: 3,
        view: 'representative',
        message: 'چون گزینهٔ «نماینده» تیک خورده، حداقل یک نماینده ثبت کنید.',
      });
    }
    if (this.applicantGuardian() && !this.guardianAgents().length) {
      issues.push({
        step: 3,
        view: 'guardian',
        message: 'چون گزینهٔ «قیم یا سرپرست» تیک خورده، حداقل یک قیم یا سرپرست ثبت کنید.',
      });
    }

    if (kind === 'Layeh' && !this.step3PartiesComplete()) {
      issues.push({
        step: 3,
        view: 'parties',
        message: 'شماره پرونده/بایگانی و مرجع قضایی پرونده را تکمیل کنید.',
      });
    }
    if (this.kindHasParties() && !this.defendantParties().length) {
      issues.push({
        step: 3,
        view: 'parties',
        message: `حداقل یک ${this.defendantSingular()} ثبت کنید.`,
      });
    }

    if (kind !== 'Layeh' && !this.contentText().trim()) {
      issues.push({ step: 3, view: 'content', message: 'متن درخواست را وارد کنید.' });
    }
    if (this.contentLength() > this.maxContentLength()) {
      issues.push({
        step: 3,
        view: 'content',
        message: `متن درخواست نباید بیشتر از ${this.fa(this.maxContentLength())} کاراکتر باشد.`,
      });
    }

    const missingDocs = this.requiredDocSlots().filter((slot) => !slot.attachment);
    if (missingDocs.length) {
      issues.push({
        step: 3,
        focusAttachments: true,
        message: `این مدرک اجباری در ضمائم بارگذاری نشده است: ${missingDocs[0].title}`,
      });
    }

    return issues;
  });

  private navigateToIssue(issue: ReadinessIssue) {
    const id = this.requestId();
    if (!id) return;
    const queryParams: Record<string, string> = { view: 'form' };
    if (issue.step === 3) {
      if (issue.focusAttachments) {
        queryParams['focus'] = 'attachments';
        queryParams['s2'] = 'files';
      } else if (issue.view && issue.view !== 'content') {
        queryParams['s3'] = issue.view;
      }
    }
    this.focusAttachments.set(!!issue.focusAttachments);
    if (issue.focusAttachments) this.stage2View.set('files');
    this.mapOpen.set(false);
    void this.router.navigate(['/requests', id, 'wizard', issue.step], { queryParams });
  }

  /** پیش از پرداخت، همهٔ موارد اجباری باید پر شده باشند؛ در غیر این صورت به اولین مورد ناقص می‌رویم. */
  proceedToPayment() {
    const issue = this.readinessIssues()[0];
    if (issue) {
      this.toast.error(issue.message);
      this.navigateToIssue(issue);
      return;
    }
    this.goToStep(5);
  }

  readonly defendantParties = computed(() => this.parties().filter((p) => p.role === 'Defendant'));

  readonly witnessParties = computed(() => this.parties().filter((p) => p.role === 'Witness'));

  /** کلید یکتای هویتی هر طرف: کد ملی برای حقیقی، شناسهٔ ملی برای حقوقی. */
  private partyKeyOf(p: { nationalCode?: string; legalId?: string }): string {
    return (p.nationalCode || p.legalId || '').trim();
  }

  private contactKey(c: Contact): string {
    return (c.nationalCode || c.fidaCode || '').trim();
  }

  private partyKeys(role: PartyDraft['role']): Set<string> {
    return new Set(
      this.parties()
        .filter((p) => p.role === role)
        .map((p) => this.partyKeyOf(p))
        .filter(Boolean),
    );
  }

  readonly step2Valid = computed(() => this.plaintiffs().length > 0);

  readonly applicantForm = this.fb.nonNullable.group({
    applicantType: ['Self', Validators.required],
    powerOfAttorneyUrl: [''],
    representativeDocUrl: [''],
  });

  /** سایر مستندات و درخواست نظریه کارشناس — در زیرمرحلهٔ «مطلع و گواه» از ضمائم. */
  readonly documentsForm = this.fb.nonNullable.group({
    otherDocuments: [''],
    expertOpinionRequested: [false],
  });

  readonly applicantValue = toSignal(this.applicantForm.valueChanges, {
    initialValue: this.applicantForm.getRawValue(),
  });

  readonly applicantType = computed(() => this.applicantValue().applicantType);

  readonly applicantDocUrl = computed(() =>
    this.applicantType() === 'Lawyer'
      ? this.applicantValue().powerOfAttorneyUrl
      : this.applicantValue().representativeDocUrl,
  );

  readonly applicantDocMissing = computed(
    () =>
      (this.applicantType() === 'Lawyer' || this.applicantType() === 'Representative') &&
      !this.applicantDocUrl(),
  );

  readonly docName = computed(() => {
    const name =
      this.applicantType() === 'Lawyer' ? this.lawyerDocName() : this.representativeDocName();
    return name || (this.applicantDocUrl() ? 'فایل بارگذاری‌شده' : '');
  });

  readonly contentForm = this.fb.nonNullable.group({
    // در لایحه، موضوع و متن اختیاری‌اند؛ در بقیهٔ اسناد در validateStepThree بررسی می‌شوند.
    subject: [''],
    content: [''],
  });

  readonly kindLabel = computed(
    () =>
      this.lookups()?.requestKinds.find((item) => item.value === this.kind())?.label ??
      KIND_LABEL[this.kind()],
  );

  readonly selectedContacts = computed(() => {
    const ids = this.selectedIds();
    return this.allContacts().filter((contact) => ids.includes(contact.id));
  });

  readonly contentValue = toSignal(this.contentForm.controls.content.valueChanges, {
    initialValue: this.contentForm.controls.content.value,
  });

  /** متن خالصِ ادیتور (بدون تگ) برای شمارش کاراکتر و اعتبارسنجی. */
  readonly contentText = computed(() => {
    const html = this.contentValue();
    if (!html) return '';
    const holder = document.createElement('div');
    holder.innerHTML = html;
    return (holder.textContent ?? '').replace(/\u00a0/g, ' ').trim();
  });

  readonly contentLength = computed(() => this.contentText().length);

  ngOnInit() {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params) => {
      const kindParam = params.get('kind');
      const id = params.get('id');

      if (kindParam) {
        this.kind.set(this.parseKind(kindParam));
        this.step.set(1);
        this.focusAttachments.set(false);
        const draft = this.route.snapshot.queryParamMap.get('draft');
        this.mapOpen.set(!draft);
        if (draft) {
          this.requestId.set(draft);
          this.loadRequest(draft, true);
        } else {
          this.requestId.set(null);
          this.request.set(null);
          this.resetStepOne();
          this.subjects.set(this.restoreSubjects(null));
          this.seedPlaintiffs();
        }
        this.loadLookups();
        this.loadContacts();
        this.loading.set(false);
        this.booting.set(false);
        return;
      }

      if (id) {
        this.requestId.set(id);
        if (id !== this.bootedId) this.booting.set(true);
        const requested = this.normalizeStep(Number(params.get('step') ?? 2));
        this.step.set(requested);
        this.focusAttachments.set(this.route.snapshot.queryParamMap.get('focus') === 'attachments');
        this.stage2View.set(
          this.route.snapshot.queryParamMap.get('s2') === 'files' ? 'files' : 'witnesses',
        );
        this.mapOpen.set(this.route.snapshot.queryParamMap.get('view') !== 'form');
        this.loadLookups();
        this.loadContacts();
        this.loadRequest(id, false, requested);
      }
    });

    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params) => {
      if (this.route.snapshot.paramMap.get('id') && this.step() === 3) {
        const s3 = params.get('s3');
        const focus = params.get('focus') === 'attachments' && !s3;
        this.focusAttachments.set(focus);
        if (focus) {
          this.stage2View.set(params.get('s2') === 'files' ? 'files' : 'witnesses');
        }
      }
    });
  }

  private loadLookups() {
    if (this.lookups()) return;
    this.api.lookups().subscribe({
      next: (lookups) => this.lookups.set(lookups),
      error: () => this.toast.error('دریافت اطلاعات پایه با خطا مواجه شد.'),
    });
  }

  private loadContacts() {
    if (this.allContacts().length) return;
    this.api.contacts().subscribe({
      next: (contacts) => this.allContacts.set(contacts),
      error: () => undefined,
    });
  }

  private loadRequest(id: string, forStepOne: boolean, requestedStep?: number) {
    const seq = ++this.loadSeq;
    this.loading.set(true);
    this.api.request(id).subscribe({
      next: (detail) => {
        // پاسخ دیررسِ ناوبری‌های قبلی نباید صفحه را به عقب برگرداند.
        if (seq !== this.loadSeq) return;
        this.loading.set(false);
        this.request.set(detail);
        this.kind.set(detail.kind);
        this.selectedIds.set(detail.contacts.map((contact) => contact.id));
        this.attachments.set(detail.attachments);
        this.contentForm.patchValue({
          subject: detail.subject ?? '',
          content: detail.content ?? '',
        });
        this.subjects.set(
          (detail.subject ?? '')
            .split('،')
            .map((item) => item.trim())
            .filter(Boolean),
        );
        if (!this.subjects().length) {
          this.subjects.set(this.restoreSubjects(detail.id));
        }
        this.applicantForm.patchValue({
          applicantType: detail.applicantType,
          powerOfAttorneyUrl: detail.powerOfAttorneyUrl ?? '',
          representativeDocUrl: detail.representativeDocUrl ?? '',
        });
        this.documentsForm.patchValue({
          otherDocuments: detail.otherDocuments ?? '',
          expertOpinionRequested: detail.expertOpinionRequested ?? false,
        });

        this.caseForm.patchValue({
          lookupMode: detail.caseInfo?.lookupModeLabel ? this.mapLookupMode(detail.caseInfo.lookupModeLabel) : 'FileNumber',
          caseNumber: detail.caseInfo?.caseNumber ?? '',
          caseSubRow: detail.caseInfo?.caseSubRow ?? '',
          archiveNumber: detail.caseInfo?.archiveNumber ?? '',
          category: detail.caseInfo?.categoryLabel ? this.mapCategory(detail.caseInfo.categoryLabel) : '',
          provinceId: detail.caseInfo?.provinceId ?? null,
          cityId: detail.caseInfo?.cityId ?? null,
          courtName: detail.caseInfo?.courtName ?? '',
          policeProvinceId: detail.caseInfo?.policeProvinceId ?? null,
          policeCityId: detail.caseInfo?.policeCityId ?? null,
          policeStation: detail.caseInfo?.policeStation ?? '',
        });

        this.parties.set(
          detail.parties
            .filter((p) => p.role === 'Defendant' || p.role === 'Witness')
            .map((p) => ({
              ...emptyParty(p.role === 'Witness' ? 'Witness' : 'Defendant'),
              role: p.role === 'Witness' ? 'Witness' : 'Defendant',
              type: p.type,
              firstName: p.firstName ?? '',
              lastName: p.lastName ?? '',
              companyName: p.companyName ?? '',
              nationalCode: p.nationalCode ?? '',
              legalId: p.legalId ?? '',
              registrationNumber: p.registrationNumber ?? '',
              registrationDate: p.registrationDate ? isoToJalaliInput(p.registrationDate) : '',
              gender: p.gender ?? '',
              birthDate: p.birthDate ? isoToJalaliInput(p.birthDate) : '',
              fatherName: p.fatherName ?? '',
              job: p.job ?? '',
              mobile: p.mobile ?? '',
              provinceId: p.provinceId ?? null,
              cityId: p.cityId ?? null,
              address: p.address ?? '',
              repFirstName: p.repFirstName ?? '',
              repLastName: p.repLastName ?? '',
              repNationalCode: p.repNationalCode ?? '',
              repGender: p.repGender ?? '',
              repBirthDate: p.repBirthDate ? isoToJalaliInput(p.repBirthDate) : '',
              repFatherName: p.repFatherName ?? '',
              repMobile: p.repMobile ?? '',
              repAddress: p.repAddress ?? '',
            })),
        );

        this.plaintiffs.set(
          detail.parties
            .filter((p) => p.role === 'Plaintiff')
            .map((p) => ({
              key: p.type === 'LegalIranian' ? p.legalId ?? '' : p.nationalCode ?? '',
              nationalCode: p.nationalCode ?? '',
              firstName: p.firstName ?? '',
              lastName: p.lastName ?? '',
              companyName: p.companyName ?? '',
              legalId: p.legalId ?? '',
              registrationNumber: p.registrationNumber ?? '',
              fullName: p.displayName,
              mobile: p.mobile ?? '',
              isSelf: !!p.nationalCode && p.nationalCode === this.auth.user()?.nationalCode,
              type: p.type,
            })),
        );

        this.agents.set(
          detail.agents.map((a) => ({
            role: a.role,
            firstName: a.firstName ?? '',
            lastName: a.lastName ?? '',
            job: a.job ?? '',
            nationalCode: a.nationalCode ?? '',
            mobile: a.mobile ?? '',
            licenseNumber: a.licenseNumber ?? '',
            relation: a.relation ?? '',
            forAllPlaintiffs: a.forAllPlaintiffs,
            plaintiffNationalCodes: a.plaintiffNationalCodes ?? [],
          })),
        );
        if (!this.plaintiffs().length) {
          this.seedPlaintiffs();
        }
        this.restoreApplicantRoles(detail.id);

        this.claims.set(
          detail.claims.map((c) => ({
            subject: c.subject,
            description: c.description ?? '',
            isFinancial: c.isFinancial ?? true,
            isProperty: c.isProperty ?? false,
            costType: c.costType as ClaimDraft['costType'],
            amount: c.amount ?? null,
            documents: c.documents ?? [],
          })),
        );

        this.complaintSubjects.set(
          detail.complaintSubjects.map((c) => ({
            subject: c.subject,
            crimeDate: c.crimeDate ? isoToJalaliInput(c.crimeDate) : '',
            provinceId: c.provinceId ?? null,
            cityId: c.cityId ?? null,
            place: c.place ?? '',
            financialLoss: c.financialLoss ?? null,
          })),
        );

        if (requestedStep === 3 && !this.focusAttachments()) {
          const s3 = this.route.snapshot.queryParamMap.get('s3');
          if (
            (s3 === 'parties' || s3 === 'lawyer' || s3 === 'representative' || s3 === 'guardian' || s3 === 'content') &&
            this.isStep3ViewEnabled(s3)
          ) {
            this.step3View.set(s3);
          } else if (this.step3HasPartyView() && !this.step3PartiesComplete()) {
            this.step3View.set('parties');
          } else {
            this.step3View.set('content');
          }
        }

        if (!forStepOne || detail.status !== 'Draft') {
          const requested = requestedStep ?? this.step();
          // درخواست در مرحلهٔ «بررسی دفتر» است؛ به‌جای پیش‌نمایش، همان مرحلهٔ بررسی دفتر را نشان بده.
          if (requested === 4 && this.isOfficeReviewStatus(detail.status)) {
            const target = this.resolveStep(detail, requested);
            if (target !== requested) {
              void this.router.navigate(['/requests', detail.id, 'wizard', target], {
                replaceUrl: true,
                queryParamsHandling: 'preserve',
              });
              return;
            }
          }

          const previewOverride =
            requested === 4 && (detail.status !== 'Draft' || detail.currentStep >= 4);
          if (!previewOverride) {
            const target = this.resolveStep(detail, requested);
            // بررسی آمادگی فقط برای پیش‌نویس‌ها پیش از ارسال؛ درخواست ارسال‌شده (مثل مرحلهٔ بررسی دفتر) به مراحل ویرایش برنمی‌گردد.
            const editableBeforeSubmit = detail.status === 'Draft' || detail.status === 'NeedsRevision';
            const issue = editableBeforeSubmit && target >= 4 ? this.readinessIssues()[0] : undefined;
            if (issue) {
              const queryParams: Record<string, string> = { view: 'form' };
              if (issue.step === 3) {
                if (issue.focusAttachments) {
                  queryParams['focus'] = 'attachments';
                  queryParams['s2'] = 'files';
                } else if (issue.view && issue.view !== 'content') {
                  queryParams['s3'] = issue.view;
                }
              }
              this.focusAttachments.set(!!issue.focusAttachments);
              if (issue.focusAttachments) this.stage2View.set('files');
              this.toast.error(issue.message);
              void this.router.navigate(['/requests', detail.id, 'wizard', issue.step], {
                replaceUrl: true,
                queryParams,
              });
              return;
            }
            if (issue || target !== requested) {
              void this.router.navigate(['/requests', detail.id, 'wizard', target], {
                replaceUrl: true,
                queryParamsHandling: 'preserve',
              });
              return;
            }
          }
        }

        this.bootedId = id;
        this.booting.set(false);
      },
      error: () => {
        if (seq !== this.loadSeq) return;
        this.loading.set(false);
        this.booting.set(false);
        this.toast.error('دریافت اطلاعات درخواست انجام نشد.');
      },
    });
  }

  private parseKind(value: string | null): RequestKind {
    const normalized = (value ?? '').toLowerCase();
    return REQUEST_KINDS.find((item) => item.kind.toLowerCase() === normalized)?.kind ?? 'Ekharnameh';
  }

  private normalizeStep(value: number) {
    if (!Number.isFinite(value)) return 2;
    return Math.min(Math.max(Math.trunc(value), 1), 9);
  }

  /** وضعیت‌هایی که درخواست در مرحلهٔ «بررسی دفتر» قرار دارد. */
  private isOfficeReviewStatus(status: RequestDetail['status']): boolean {
    return (
      status === 'AwaitingOffice' ||
      status === 'AcceptedByOffice' ||
      status === 'Revised' ||
      status === 'Rejected'
    );
  }

  private resolveStep(detail: RequestDetail, requested: number): number {
    switch (detail.status) {
      case 'Draft': {
        const max = detail.currentStep >= 4 ? 5 : detail.currentStep >= 3 ? 3 : 2;
        const step = this.normalizeStep(requested);
        if (step === 4 && detail.currentStep < 4) return Math.min(max, 3);
        if (step === 5 && detail.currentStep < 4) return max;
        return Math.min(step, max);
      }
      case 'AwaitingPayment':
        return 5;
      case 'NeedsRevision':
        return requested <= 2 ? 2 : 3;
      case 'AwaitingOffice':
      case 'AcceptedByOffice':
      case 'Revised':
      case 'Rejected':
        return 6;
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
  }

  onDetailLoaded(detail: RequestDetail) {
    this.request.set(detail);
    this.kind.set(detail.kind);
    const target = this.resolveStep(detail, this.step());
    if (target !== this.step()) {
      void this.router.navigate(['/requests', detail.id, 'wizard', target], {
        replaceUrl: true,
        queryParamsHandling: 'preserve',
      });
    }
  }

  onDetailChanged(detail: RequestDetail) {
    this.request.set(detail);
    this.kind.set(detail.kind);
    const target = this.resolveStep(detail, Math.min(this.step() + 1, 9));
    if (target !== this.step()) {
      void this.router.navigate(['/requests', detail.id, 'wizard', target], {
        queryParamsHandling: 'preserve',
      });
    }
  }

  openTicketsFromMap() {
    this.mapOpen.set(false);
    this.detailRef()?.openTicketsModal();
  }

  readonly activeStage = computed(() => {
    const s = this.step();
    if (s <= 2) return 1;
    if (s === 3) return this.focusAttachments() ? 2 : 1;
    return s - 1;
  });

  readonly currentStageTitle = computed(() => this.stageBoxes[this.activeStage() - 1]?.title ?? '');
  readonly currentStageHint = computed(() => this.stageBoxes[this.activeStage() - 1]?.hint ?? '');
  readonly totalStages = this.stageBoxes.length;
  readonly completedStages = computed(
    () => this.stageBoxes.filter((box) => this.isStageDone(box.n)).length,
  );
  readonly stageProgress = computed(() =>
    Math.round(
      ((Math.max(this.activeStage(), this.reachedStage()) - 1) / this.stageBoxes.length) * 100,
    ),
  );

  canVisitStep(target: number): boolean {
    if (target >= 1 && target <= 3 && !this.canEdit()) return false;
    if (target <= 1) return true;
    const detail = this.request();
    if (!detail) return false;
    if (target === 4 && this.previewAvailable()) return true;
    return this.resolveStep(detail, target) === target;
  }

  readonly previewAvailable = computed(() => {
    const detail = this.request();
    if (!detail) return false;
    return detail.status !== 'Draft' || detail.currentStep >= 4;
  });

  readonly previewEditable = computed(() => {
    const status = this.request()?.status;
    return status === 'Draft' || status === 'AwaitingPayment';
  });

  /** فقط پیش‌نویس و درخواست نیازمند اصلاح قابل ویرایش است. */
  readonly canEdit = computed(() => {
    const status = this.request()?.status;
    if (!status) return true;
    return status === 'Draft' || status === 'NeedsRevision';
  });

  /** مرحله‌ای که درخواست تا آن پیش رفته است؛ مستقل از مرحله‌ای که کاربر باز کرده. */
  readonly reachedStage = computed(() => {
    const detail = this.request();
    if (!detail) return this.activeStage();
    switch (detail.status) {
      case 'Draft':
        if (detail.currentStep >= 4) return 3;
        if (detail.currentStep >= 3) return 2;
        return 1;
      case 'NeedsRevision':
        return 2;
      case 'AwaitingPayment':
        return 4;
      case 'AwaitingOffice':
      case 'AcceptedByOffice':
      case 'Revised':
      case 'Rejected':
        return 5;
      case 'AwaitingCourtFee':
        return 6;
      case 'PaymentConfirmed':
      case 'AwaitingSignature':
        return 7;
      case 'Completed':
      case 'Archived':
        return 9;
      default:
        return 3;
    }
  });

  isStageDone(n: number): boolean {
    return n < this.reachedStage() && this.activeStage() !== n;
  }

  canOpenStage(box: { steps: number[] }): boolean {
    if (!this.requestId()) return box.steps.includes(1);
    return box.steps.some((target) => this.canVisitStep(target));
  }

  openStage(box: { steps: number[]; focus?: string }): void {
    const id = this.requestId();
    if (!id) {
      if (!box.steps.includes(1)) return;
      this.mapOpen.set(false);
      return;
    }
    if (!this.canOpenStage(box)) return;

    const target = box.focus === 'attachments' ? 3 : box.steps[0];
    if (target >= 4) {
      const issue = this.readinessIssues()[0];
      if (issue) {
        this.toast.error(issue.message);
        this.navigateToIssue(issue);
        return;
      }
    }

    this.mapOpen.set(false);
    const stage2 = this.focusAttachments() ? this.stage2View() : 'witnesses';
    this.focusAttachments.set(box.focus === 'attachments');
    if (box.focus === 'attachments') {
      this.stage2View.set(stage2);
    }
    const queryParams: Record<string, string> = { view: 'form' };
    if (box.focus === 'attachments') {
      queryParams['focus'] = 'attachments';
      queryParams['s2'] = stage2;
    }
    void this.router.navigate(['/requests', id, 'wizard', target], { queryParams });
  }

  goToStep(step: number) {
    const id = this.requestId();
    if (!id) return;
    if (!this.canVisitStep(step)) return;
    this.focusAttachments.set(false);
    this.mapOpen.set(false);
    const target = this.normalizeStep(step);
    if (target >= 4) {
      const issue = this.readinessIssues()[0];
      if (issue) {
        this.toast.error(issue.message);
        this.navigateToIssue(issue);
        return;
      }
    }
    // کلیک روی گام فعلی نیازی به ناوبری دوباره ندارد.
    if (target === this.step()) return;
    const queryParams: Record<string, string> = { view: 'form' };
    if (target === 3) queryParams['s3'] = this.step3View();
    void this.router.navigate(['/requests', id, 'wizard', target], { queryParams });
  }

  backToContent() {
    this.step3View.set('content');
    this.goToStep(3);
  }

  goToCurrentStage() {
    const detail = this.request();
    if (!detail) return;
    const target = this.resolveStep(detail, this.step());
    this.mapOpen.set(false);
    void this.router.navigate(['/requests', detail.id, 'wizard', target], {
      queryParams: { view: 'form' },
    });
  }

  private resetStepOne() {
    this.applicantForm.reset({
      applicantType: 'Self',
      powerOfAttorneyUrl: '',
      representativeDocUrl: '',
    });
    this.documentsForm.reset({
      otherDocuments: '',
      expertOpinionRequested: false,
    });
    this.contentForm.reset({ subject: '', content: '' });
    this.caseForm.reset({
      lookupMode: 'FileNumber',
      caseNumber: '',
      caseSubRow: '',
      archiveNumber: '',
      category: '',
      provinceId: null,
      cityId: null,
      courtName: '',
      policeProvinceId: null,
      policeCityId: null,
      policeStation: '',
    });
    this.parties.set([]);
    this.agents.set([]);
    this.claims.set([]);
    this.complaintSubjects.set([]);
    this.subjects.set([]);
    this.selectedIds.set([]);
    this.attachments.set([]);
    this.lawyerDocName.set('');
    this.representativeDocName.set('');
    this.applicantSelf.set(true);
    this.applicantLawyer.set(false);
    this.applicantRepresentative.set(false);
    this.applicantGuardian.set(false);
    this.step1Submitted.set(false);
    this.step3Submitted.set(false);
  }

  /** تیک «خودم»: با خوردن تیک، گزینه‌های وکیل/نماینده/قیم یا سرپرست غیرفعال و پاک می‌شوند. */
  onApplicantSelfChange(checked: boolean) {
    this.applicantSelf.set(checked || true);
    this.persistApplicantRoles();
  }

  /** تیک هر یک از گزینه‌های وکیل/نماینده/قیم یا سرپرست مرحلهٔ همان نقش را فعال یا غیرفعال می‌کند. */
  toggleApplicantRole(role: 'lawyer' | 'representative' | 'guardian', checked: boolean) {
    if (role === 'lawyer') this.applicantLawyer.set(checked);
    else if (role === 'representative') this.applicantRepresentative.set(checked);
    else this.applicantGuardian.set(checked);
    this.persistApplicantRoles();
  }

  private applicantRolesKey(id: string | null): string {
    return `adliran.wizard.roles.${id ?? 'new'}`;
  }

  private persistApplicantRoles(id: string | null = this.requestId()): void {
    try {
      localStorage.setItem(
        this.applicantRolesKey(id),
        JSON.stringify({
          self: this.applicantSelf(),
          lawyer: this.applicantLawyer(),
          representative: this.applicantRepresentative(),
          guardian: this.applicantGuardian(),
        }),
      );
    } catch {
      // نادیده گرفتن خطای دسترسی به حافظهٔ مرورگر
    }
  }

  private restoreApplicantRoles(id: string): void {
    let stored: { self?: boolean; lawyer?: boolean; representative?: boolean; guardian?: boolean } | null =
      null;
    try {
      const raw = localStorage.getItem(this.applicantRolesKey(id));
      if (raw) stored = JSON.parse(raw);
    } catch {
      stored = null;
    }

    const fromAgents = {
      lawyer: this.lawyerAgents().length > 0,
      representative: this.representativeAgents().length > 0,
      guardian: this.guardianAgents().length > 0,
    };
    const roles = stored
      ? {
          lawyer: !!stored.lawyer,
          representative: !!stored.representative,
          guardian: !!stored.guardian,
        }
      : fromAgents;
    const hasRole = roles.lawyer || roles.representative || roles.guardian;
    this.applicantSelf.set(true);
    this.applicantLawyer.set(hasRole && roles.lawyer);
    this.applicantRepresentative.set(hasRole && roles.representative);
    this.applicantGuardian.set(hasRole && roles.guardian);
  }

  submitStepOne() {
    this.step1Submitted.set(true);

    if (this.kind() === 'Ekharnameh' && !this.subjects().length) {
      this.toast.error('حداقل یک موضوع برای اظهارنامه انتخاب کنید.');
      return;
    }

    if (this.kind() === 'Shekvaieh' && !this.complaintSubjects().length) {
      this.toast.error('حداقل یک موضوع شکایت اضافه کنید.');
      return;
    }

    if (this.kind() === 'Dadkhast' && !this.claims().length) {
      this.toast.error('حداقل یک خواسته برای دادخواست اضافه کنید.');
      return;
    }

    if (this.kind() === 'Layeh' && !this.subjects().length) {
      this.toast.error('حداقل یک موضوع برای لایحه انتخاب کنید.');
      return;
    }

    const existingId = this.requestId();
    if (existingId) {
      this.saving.set(true);
      // در شکوائیه، موضوع‌های شکایت همان گام اول ذخیره می‌شوند؛ در دادخواست خواسته‌ها.
      const save$ =
        this.kind() === 'Shekvaieh'
          ? this.api.saveDetails(existingId, {
              complaintSubjects: this.complaintSubjectsPayload(),
            })
          : this.api.saveClaims(existingId, this.claimsPayload());
      save$.subscribe({
        next: () => {
          this.saving.set(false);
          void this.router.navigate(['/requests', existingId, 'wizard', 2], {
            queryParams: { view: 'form' },
          });
        },
        error: (error) => {
          this.saving.set(false);
          this.toast.error(error?.error?.message ?? 'ثبت اطلاعات این مرحله انجام نشد.');
        },
      });
      return;
    }

    this.saving.set(true);
    this.api
      .createRequest({
        kind: this.kind(),
        applicantType: 'Self',
      })
      .subscribe({
        next: (detail) => {
          this.saving.set(false);
          this.requestId.set(detail.id);
          this.request.set(detail);
          this.kind.set(detail.kind);
          this.persistApplicantRoles(detail.id);
          // موضوع‌های انتخاب‌شده در گام اول به شناسهٔ درخواست جدید منتقل می‌شوند.
          const pending = this.restoreSubjects(null);
          if (pending.length) {
            try {
              sessionStorage.setItem(this.subjectsKey(detail.id), JSON.stringify(pending));
            } catch {
              // نادیده گرفتن خطای دسترسی به حافظهٔ مرورگر
            }
          }

          const goNext = () => {
            this.toast.success(`${this.documentTitle()} جدید ایجاد شد. ${this.step2Hint()}`);
            void this.router.navigate(['/requests', detail.id, 'wizard', 2], {
              queryParams: { view: 'form' },
            });
          };

          // در شکوائیه موضوع‌های شکایت باید همان لحظهٔ ساخت ذخیره شوند؛ وگرنه با بارگذاری مجدد سند از دست می‌روند.
          const complaintPayload = this.kind() === 'Shekvaieh' ? this.complaintSubjectsPayload() : [];
          if (!complaintPayload.length) {
            goNext();
            return;
          }

          this.saving.set(true);
          this.api.saveDetails(detail.id, { complaintSubjects: complaintPayload }).subscribe({
            next: () => {
              this.saving.set(false);
              goNext();
            },
            error: (error) => {
              this.saving.set(false);
              this.toast.error(error?.error?.message ?? 'ذخیرهٔ موضوعات شکایت انجام نشد.');
            },
          });
        },
        error: (error) => {
          this.saving.set(false);
          this.toast.error(error?.error?.message ?? 'ایجاد درخواست انجام نشد.');
        },
      });
  }

  onApplicantFile(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;

    this.uploadingDoc.set(true);
    this.api.upload(file).subscribe({
      next: (attachment) => {
        this.uploadingDoc.set(false);
        if (this.applicantForm.controls.applicantType.value === 'Lawyer') {
          this.lawyerDocName.set(attachment.fileName);
          this.applicantForm.controls.powerOfAttorneyUrl.setValue(attachment.url);
        } else {
          this.representativeDocName.set(attachment.fileName);
          this.applicantForm.controls.representativeDocUrl.setValue(attachment.url);
        }
        this.toast.success('فایل با موفقیت بارگذاری شد.');
      },
      error: (error) => {
        this.uploadingDoc.set(false);
        this.toast.error(error?.error?.message ?? 'بارگذاری فایل انجام نشد.');
      },
    });
    input.value = '';
  }

  toggleContact(id: string) {
    this.selectedIds.update((ids) =>
      ids.includes(id) ? ids.filter((item) => item !== id) : [...ids, id],
    );
  }

  isSelected(id: string) {
    return this.selectedIds().includes(id);
  }

  openContactModal() {
    this.contactIndex.set(this.selectedIds().length + 1);
    this.contactModalOpen.set(true);
    this.dropdownOpen.set(false);
  }

  closeContactModal() {
    this.contactModalOpen.set(false);
  }

  onContactSaved(contact: Contact) {
    this.allContacts.update((items) => [contact, ...items.filter((item) => item.id !== contact.id)]);
    this.selectedIds.update((ids) => (ids.includes(contact.id) ? ids : [...ids, contact.id]));
    this.contactModalOpen.set(false);
  }

  saveContacts() {
    const id = this.requestId();
    if (!id) return;
    if (!this.selectedIds().length) {
      this.toast.error('حداقل یک مخاطب برای درخواست انتخاب کنید.');
      return;
    }

    this.saving.set(true);
    this.api.saveContacts(id, this.selectedIds()).subscribe({
      next: () => {
        this.saving.set(false);
        this.toast.success('مخاطبین درخواست ثبت شد.');
        void this.router.navigate(['/requests', id, 'wizard', 3], {
          queryParams: { view: 'form' },
        });
      },
      error: (error) => {
        this.saving.set(false);
        this.toast.error(error?.error?.message ?? 'ثبت مخاطبین انجام نشد.');
      },
    });
  }

  openAttachmentModal() {
    this.attachmentTitle.set('');
    this.attachmentFile = null;
    this.attachmentFileName.set('');
    this.attachmentModalOpen.set(true);
  }

  closeAttachmentModal() {
    this.attachmentModalOpen.set(false);
  }

  onAttachmentSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0] ?? null;
    input.value = '';
    if (!file) return;
    if (!this.validateUpload(file)) return;
    this.attachmentFile = file;
    this.attachmentFileName.set(file.name);
  }

  submitAttachment() {
    const title = this.attachmentTitle().trim();
    if (!title) {
      this.toast.error('عنوان ضمائم را وارد کنید.');
      return;
    }
    const file = this.attachmentFile;
    if (!file) {
      this.toast.error('فایل ضمیمه را انتخاب کنید.');
      return;
    }

    this.uploading.set(true);
    this.api.upload(file, title).subscribe({
      next: (attachment) => {
        this.uploading.set(false);
        this.attachments.update((items) => [...items, attachment]);
        this.closeAttachmentModal();
        this.toast.success('ضمیمه اضافه شد.');
      },
      error: (error) => {
        this.uploading.set(false);
        this.toast.error(error?.error?.message ?? 'بارگذاری فایل انجام نشد.');
      },
    });
  }

  /** بارگذاری مدرک اجباری مربوط به یک وکیل/نماینده/قیم با عنوان ثابت. */
  uploadRequiredDoc(slot: RequiredDocSlot, event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file || !this.validateUpload(file)) return;

    this.uploading.set(true);
    this.api.upload(file, slot.title).subscribe({
      next: (attachment) => {
        this.uploading.set(false);
        this.attachments.update((items) => [
          ...items.filter((item) => (item.title ?? '').trim() !== slot.title),
          attachment,
        ]);
        this.toast.success('مدرک ضمیمه شد.');
      },
      error: (error) => {
        this.uploading.set(false);
        this.toast.error(error?.error?.message ?? 'بارگذاری فایل انجام نشد.');
      },
    });
  }

  removeRequiredDoc(slot: RequiredDocSlot) {
    if (!slot.attachment) return;
    const id = slot.attachment.id;
    this.attachments.update((items) => items.filter((item) => item.id !== id));
  }

  private validateUpload(file: File): boolean {
    if (file.size > 5 * 1024 * 1024) {
      this.toast.error(`حجم فایل «${file.name}» بیشتر از ۵ مگابایت است.`);
      return false;
    }
    if (!/\.(jpg|jpeg|png|pdf)$/i.test(file.name)) {
      this.toast.error(`فرمت فایل «${file.name}» مجاز نیست.`);
      return false;
    }
    return true;
  }

  removeAttachment(id: string) {
    this.attachments.update((items) => items.filter((item) => item.id !== id));
  }

  isImageAttachment(file: Attachment | null | undefined): boolean {
    if (!file) return false;
    return (
      (file.contentType ?? '').startsWith('image/') ||
      /\.(jpe?g|png|webp|gif)$/i.test(file.fileName ?? '')
    );
  }

  openImagePreview(title: string, file: Attachment | null | undefined) {
    if (!file || !this.isImageAttachment(file)) return;
    this.imagePreview.set({
      title: title.trim() || file.fileName,
      url: this.api.fileUrl(file.url),
      fileName: file.fileName,
    });
  }

  closeImagePreview() {
    this.imagePreview.set(null);
  }

  /** دانلود تصویر: ابتدا پنجرهٔ «ذخیره در کجا» باز می‌شود و سپس فایل نوشته می‌شود. */
  downloadPreview() {
    const image = this.imagePreview();
    if (!image) return;
    void this.fileSave.save(image.url, image.fileName);
  }

  fileUrl(url?: string | null) {
    return this.api.fileUrl(url);
  }

  saveContent() {
    this.step3Submitted.set(true);

    if (!this.validateStepThree()) {
      return;
    }

    const id = this.requestId();
    if (!id) return;

    const isRevision = this.request()?.status === 'NeedsRevision';
    const value = this.contentForm.getRawValue();
    const subject = this.documentSubject(value.subject || this.documentTitle());
    this.saving.set(true);

    const persistContent = () => {
      this.api
        .saveContent(id, {
          subject,
          content: value.content,
          attachmentIds: this.attachments().map((item) => item.id),
        })
        .subscribe({
          next: () => {
            if (isRevision) {
              this.api.resubmit(id).subscribe({
                next: () => {
                  this.saving.set(false);
                  this.toast.success('اصلاحات ثبت شد و درخواست برای بازبینی مجدد به دفتر قضایی ارسال شد.');
                  void this.router.navigate(['/requests', id, 'wizard', 6], {
                    queryParams: { view: 'form' },
                  });
                },
                error: (error) => {
                  this.saving.set(false);
                  this.toast.error(error?.error?.message ?? 'ارسال مجدد درخواست انجام نشد.');
                },
              });
              return;
            }

            this.saving.set(false);
            this.toast.success('موضوع و شرح ثبت شد. اکنون مطلع و گواه را اضافه کنید.');
            this.stage2View.set('witnesses');
            this.mapOpen.set(false);
            void this.router.navigate(['/requests', id, 'wizard', 3], {
              queryParams: { view: 'form', focus: 'attachments', s2: 'witnesses' },
            });
          },
          error: (error) => {
            this.saving.set(false);
            this.toast.error(error?.error?.message ?? 'ثبت محتوا انجام نشد.');
          },
        });
    };

    persistContent();
  }

  private validateStepThree(): boolean {
    if (!this.validatePartiesAndClaims()) {
      return false;
    }

    if (!this.validateRequiredAgentsBefore('content')) {
      return false;
    }

    if (this.kind() !== 'Layeh' && !this.contentText().trim()) {
      this.toast.error('متن درخواست را وارد کنید.');
      return false;
    }

    if (this.contentLength() > this.maxContentLength()) {
      this.toast.error(
        `متن درخواست نباید بیشتر از ${this.fa(this.maxContentLength())} کاراکتر باشد.`,
      );
      return false;
    }

    return true;
  }

  private hasCourt(): boolean {
    const v = this.caseForm.getRawValue();
    return !!v.provinceId && !!v.cityId && !!v.courtName;
  }

  saveStepThreeParties() {
    const id = this.requestId();
    if (!id) return;

    if (!this.validatePartiesAndClaims()) return;

    const plaintiffParties: SaveParty[] = this.plaintiffs().map((p) => ({
      role: 'Plaintiff',
      type: p.type,
      firstName: p.firstName || null,
      lastName: p.lastName || null,
      companyName: p.companyName || null,
      nationalCode: p.nationalCode || null,
      legalId: p.legalId || null,
      registrationNumber: p.registrationNumber || null,
      mobile: p.mobile || null,
    }));

    const details: SaveRequestDetails = {
      parties: [...plaintiffParties, ...this.parties().map((p) => this.toSaveParty(p))],
      claims: this.claimsPayload(),
      ...(this.kind() === 'Shekvaieh' ? { complaintSubjects: this.complaintSubjectsPayload() } : {}),
    };

    if (this.kind() === 'Layeh') {
      const v = this.caseForm.getRawValue();
      const numberOk =
        v.lookupMode === 'FileNumber' ? !!v.caseNumber && !!v.caseSubRow : !!v.archiveNumber;

      if (!v.lookupMode || !numberOk) {
        this.toast.error('شماره پرونده و ردیف فرعی (یا شماره بایگانی) را تکمیل کنید.');
        return;
      }

      if (!this.hasCourt()) {
        this.toast.error('استان، شهر و مرجع قضایی پرونده را انتخاب کنید.');
        return;
      }

      details.caseInfo = {
        lookupMode: v.lookupMode,
        caseNumber: v.caseNumber || null,
        caseSubRow: v.caseSubRow || null,
        archiveNumber: v.archiveNumber || null,
        provinceId: v.provinceId,
        cityId: v.cityId,
        courtName: v.courtName || null,
      };
    } else if (this.kindHasParties() && !this.defendantParties().length) {
      this.toast.error(`حداقل یک ${this.defendantSingular()} ثبت کنید.`);
      return;
    }

    this.saving.set(true);
    this.api.saveDetails(id, details).subscribe({
      next: () => {
        this.saving.set(false);
        this.step3View.set(this.nextStep3ViewAfter('parties'));
        this.focusAttachments.set(false);
      },
      error: (error) => {
        this.saving.set(false);
        this.toast.error(error?.error?.message ?? 'ثبت اطلاعات این مرحله انجام نشد.');
      },
    });
  }

  saveLawyerStep() {
    if (!this.validateRequiredAgentsBefore('representative')) return;
    this.persistAgents(() => {
      this.step3View.set(this.nextStep3ViewAfter('lawyer'));
    });
  }

  saveRepresentativeStep() {
    if (!this.validateRequiredAgentsBefore('guardian')) return;
    this.persistAgents(() => {
      this.step3View.set(this.nextStep3ViewAfter('representative'));
    });
  }

  saveGuardianStep() {
    if (!this.validateRequiredAgentsBefore('content')) return;
    this.persistAgents(() => {
      this.step3View.set(this.nextStep3ViewAfter('guardian'));
    });
  }

  /** پیش از عبور از این مرحله، شروط وابسته به نوع سند باید کامل باشند. */
  private validatePartiesAndClaims(): boolean {
    if (this.kind() === 'Dadkhast' && !this.claims().length) {
      this.toast.error('حداقل یک خواسته برای دادخواست اضافه کنید.');
      return false;
    }
    if (this.kind() === 'Shekvaieh' && !this.complaintSubjects().length) {
      this.toast.error('حداقل یک موضوع شکایت اضافه کنید.');
      return false;
    }
    if (this.kind() === 'Ekharnameh' && !this.hasStageOneSubject()) {
      this.toast.error('حداقل یک موضوع برای اظهارنامه انتخاب کنید.');
      return false;
    }
    if (this.kind() === 'Layeh' && !this.hasStageOneSubject()) {
      this.toast.error('حداقل یک موضوع برای لایحه انتخاب کنید.');
      return false;
    }
    if (this.kind() === 'Layeh' && !this.step3PartiesComplete()) {
      this.toast.error('شماره پرونده/بایگانی و مرجع قضایی پرونده را تکمیل کنید.');
      return false;
    }
    if (this.kindHasParties() && !this.defendantParties().length) {
      this.toast.error(`حداقل یک ${this.defendantSingular()} ثبت کنید.`);
      return false;
    }
    return true;
  }

  /** هر نقشی که تیک خورده باید حداقل یک شخص ثبت‌شده داشته باشد. */
  private validateRequiredAgentsBefore(
    view: 'lawyer' | 'representative' | 'guardian' | 'content',
  ): boolean {
    if (view !== 'lawyer' && this.applicantLawyer() && !this.lawyerAgents().length) {
      this.toast.error('چون گزینهٔ «وکیل» تیک خورده، حداقل یک وکیل ثبت کنید.');
      return false;
    }
    if (
      (view === 'guardian' || view === 'content') &&
      this.applicantRepresentative() &&
      !this.representativeAgents().length
    ) {
      this.toast.error('چون گزینهٔ «نماینده» تیک خورده، حداقل یک نماینده ثبت کنید.');
      return false;
    }
    if (view === 'content' && this.applicantGuardian() && !this.guardianAgents().length) {
      this.toast.error('چون گزینهٔ «قیم یا سرپرست» تیک خورده، حداقل یک قیم یا سرپرست ثبت کنید.');
      return false;
    }
    return true;
  }

  private persistAgents(onSuccess: () => void) {
    const id = this.requestId();
    if (!id) return;
    if (!this.validatePartiesAndClaims()) return;

    const agents: SaveAgent[] = this.agents().map((a) => ({
      role: a.role,
      firstName: a.firstName || null,
      lastName: a.lastName || null,
      job: a.job || null,
      nationalCode: a.nationalCode || null,
      mobile: a.mobile || null,
      licenseNumber: a.licenseNumber || null,
      relation: a.relation || null,
      forAllPlaintiffs: a.forAllPlaintiffs,
      plaintiffNationalCodes: a.forAllPlaintiffs ? [] : a.plaintiffNationalCodes,
    }));

    this.saving.set(true);
    this.api.saveDetails(id, { agents }).subscribe({
      next: () => {
        this.saving.set(false);
        onSuccess();
      },
      error: (error) => {
        this.saving.set(false);
        this.toast.error(error?.error?.message ?? 'ثبت وکیل یا نماینده انجام نشد.');
      },
    });
  }

  /** زیرمرحله‌های مرحلهٔ ۱ به ترتیب نمایش؛ فقط مراحل فعال (طبق چک‌باکس‌های گام اول) قرار می‌گیرند. */
  private readonly step3Order = computed<readonly string[]>(() => {
    const flow = this.step3HasPartyView()
      ? ['parties', 'lawyer', 'representative', 'guardian', 'content']
      : ['lawyer', 'representative', 'guardian', 'content'];
    return flow.filter((view) =>
      this.isStep3ViewEnabled(view as 'parties' | 'lawyer' | 'representative' | 'guardian' | 'content'),
    );
  });

  /** زیرمرحلهٔ بعدیِ فعال بعد از view؛ اگر مرحله‌ای بعد از آن فعال نباشد «شرح». */
  private nextStep3ViewAfter(
    view: 'parties' | 'lawyer' | 'representative' | 'guardian',
  ): 'lawyer' | 'representative' | 'guardian' | 'content' {
    const order = this.step3Order();
    const index = order.indexOf(view);
    const next = index >= 0 ? order[index + 1] : 'content';
    return (next as 'lawyer' | 'representative' | 'guardian' | 'content') ?? 'content';
  }

  /** زیرمرحلهٔ فعالِ قبلی قبل از view؛ اگر نباشد null. */
  private prevStep3ViewBefore(
    view: 'lawyer' | 'representative' | 'guardian' | 'content',
  ): 'parties' | 'lawyer' | 'representative' | 'guardian' | null {
    const order = this.step3Order();
    const index = order.indexOf(view);
    return index > 0 ? (order[index - 1] as 'parties' | 'lawyer' | 'representative' | 'guardian') : null;
  }

  isStep3Done(view: 'parties' | 'lawyer' | 'representative' | 'guardian' | 'content'): boolean {
    if (this.step() !== 3) return this.step() > 3;
    return this.step3Order().indexOf(view) < this.step3Order().indexOf(this.step3View());
  }

  /** شمارهٔ نمایشی زیرمرحله؛ با حذف مرحلهٔ نماینده خودکار جابه‌جا می‌شود. */
  step3Num(view: 'parties' | 'lawyer' | 'representative' | 'guardian' | 'content'): string {
    return (this.step3Order().indexOf(view) + 1).toLocaleString('fa-IR');
  }

  goToStepThree(view: 'parties' | 'lawyer' | 'representative' | 'guardian' | 'content') {
    const id = this.requestId();
    if (!id || !this.canVisitStep(3)) return;
    if (!this.isStep3ViewEnabled(view)) return;
    if (view !== 'parties' && !this.validatePartiesAndClaims()) return;
    if (view !== 'parties' && !this.validateRequiredAgentsBefore(view)) return;
    this.focusAttachments.set(false);
    this.step3View.set(view);
    this.mapOpen.set(false);
    void this.router.navigate(['/requests', id, 'wizard', 3], {
      queryParams: { view: 'form', s3: view },
    });
  }

  goToStage2(view: 'witnesses' | 'files') {
    const id = this.requestId();
    if (!id || !this.canVisitStep(3)) return;
    this.stage2View.set(view);
    this.focusAttachments.set(true);
    this.mapOpen.set(false);
    void this.router.navigate(['/requests', id, 'wizard', 3], {
      queryParams: { view: 'form', focus: 'attachments', s2: view },
    });
  }

  backFromContent() {
    this.step3View.set(this.prevStep3ViewBefore('content') ?? 'parties');
  }

  backFromGuardian() {
    this.step3View.set(this.prevStep3ViewBefore('guardian') ?? 'parties');
  }

  backFromRepresentative() {
    this.step3View.set(this.prevStep3ViewBefore('representative') ?? 'parties');
  }

  backFromLawyer() {
    if (this.step3HasPartyView()) {
      this.step3View.set('parties');
      return;
    }
    this.backToContacts();
  }

  private step3PartiesComplete(): boolean {
    if (this.kind() === 'Layeh') {
      const v = this.caseForm.getRawValue();
      const numberOk =
        v.lookupMode === 'FileNumber' ? !!v.caseNumber && !!v.caseSubRow : !!v.archiveNumber;
      return !!v.lookupMode && numberOk && !!v.provinceId && !!v.cityId && !!v.courtName;
    }
    if (this.kindHasParties()) {
      return this.defendantParties().length > 0;
    }
    return true;
  }

  /** زیرمرحلهٔ اول ضمائم: ثبت مطلع و گواه (اختیاری) و رفتن به بارگذاری فایل‌ها. */
  saveWitnessStep() {
    const id = this.requestId();
    if (!id) return;

    const plaintiffParties: SaveParty[] = this.plaintiffs().map((p) => ({
      role: 'Plaintiff',
      type: p.type,
      firstName: p.firstName || null,
      lastName: p.lastName || null,
      companyName: p.companyName || null,
      nationalCode: p.nationalCode || null,
      legalId: p.legalId || null,
      registrationNumber: p.registrationNumber || null,
      mobile: p.mobile || null,
    }));

    this.saving.set(true);
    this.api
      .saveDetails(id, {
        parties: [...plaintiffParties, ...this.parties().map((p) => this.toSaveParty(p))],
        claims: this.claimsPayload(),
        ...(this.kind() === 'Shekvaieh' ? { complaintSubjects: this.complaintSubjectsPayload() } : {}),
      })
      .subscribe({
        next: () => {
          const docs = this.documentsForm.getRawValue();
          this.api
            .saveDocuments(id, {
              otherDocuments: docs.otherDocuments.trim() || null,
              expertOpinionRequested: docs.expertOpinionRequested,
            })
            .subscribe({
              next: () => {
                this.saving.set(false);
                this.toast.success('مطلع و گواه ثبت شد. اکنون فایل‌های پیوست را بارگذاری کنید.');
                this.goToStage2('files');
              },
              error: (error) => {
                this.saving.set(false);
                this.toast.error(error?.error?.message ?? 'ثبت سایر مستندات انجام نشد.');
              },
            });
        },
        error: (error) => {
          this.saving.set(false);
          this.toast.error(error?.error?.message ?? 'ثبت مطلع و گواه انجام نشد.');
        },
      });
  }

  /** زیرمرحلهٔ دوم ضمائم: ثبت فایل‌های پیوست و رفتن به پیش‌نمایش. */
  saveAttachmentsStep() {
    const id = this.requestId();
    if (!id) return;

    const missing = this.requiredDocSlots().filter((slot) => !slot.attachment);
    if (missing.length) {
      this.toast.error(`این مدرک ضمیمه نشده است: ${missing[0].title}`);
      return;
    }
    if (!this.validateStepThree()) {
      return;
    }

    const detail = this.request();
    const value = this.contentForm.getRawValue();
    const subject = this.documentSubject(value.subject || detail?.subject || this.documentTitle());
    const content = value.content || detail?.content || '';
    const isRevision = detail?.status === 'NeedsRevision';

    this.saving.set(true);
    this.api
      .saveContent(id, {
        subject,
        content,
        attachmentIds: this.attachments().map((item) => item.id),
      })
      .subscribe({
        next: () => {
          if (isRevision) {
            this.api.resubmit(id).subscribe({
              next: () => {
                this.saving.set(false);
                this.toast.success('اصلاحات ثبت شد و درخواست برای بازبینی مجدد به دفتر قضایی ارسال شد.');
                void this.router.navigate(['/requests', id, 'wizard', 6], {
                  queryParams: { view: 'form' },
                });
              },
              error: (error) => {
                this.saving.set(false);
                this.toast.error(error?.error?.message ?? 'ارسال مجدد درخواست انجام نشد.');
              },
            });
            return;
          }

          this.saving.set(false);
          this.toast.success('ضمائم ثبت شد. لطفاً اطلاعات را بررسی و پرداخت را انجام دهید.');
          void this.router.navigate(['/requests', id, 'wizard', 4], {
            queryParams: { view: 'form' },
          });
        },
        error: (error) => {
          this.saving.set(false);
          this.toast.error(error?.error?.message ?? 'ثبت ضمائم انجام نشد.');
        },
      });
  }

  saveStepTwo() {
    const id = this.requestId();
    if (!id) return;

    if (this.kind() !== 'Layeh' && !this.plaintiffs().length) {
      this.toast.error(`حداقل یک ${this.plaintiffSingular()} انتخاب کنید.`);
      return;
    }

    const plaintiffParties: SaveParty[] = this.plaintiffs().map((p) => ({
      role: 'Plaintiff',
      type: p.type,
      firstName: p.firstName || null,
      lastName: p.lastName || null,
      companyName: p.companyName || null,
      nationalCode: p.nationalCode || null,
      legalId: p.legalId || null,
      registrationNumber: p.registrationNumber || null,
      mobile: p.mobile || null,
    }));

    this.saving.set(true);
    this.api
      .saveDetails(id, {
        parties: [...plaintiffParties, ...this.parties().map((p) => this.toSaveParty(p))],
        claims: this.claimsPayload(),
        ...(this.kind() === 'Shekvaieh' ? { complaintSubjects: this.complaintSubjectsPayload() } : {}),
      })
      .subscribe({
        next: () => {
          this.saving.set(false);
          const nextView =
            this.step3HasPartyView() && !this.step3PartiesComplete()
              ? 'parties'
              : this.nextStep3ViewAfter('parties');
          this.step3View.set(nextView);
          void this.router.navigate(['/requests', id, 'wizard', 3], {
            queryParams: { view: 'form', s3: nextView },
          });
        },
        error: (error) => {
          this.saving.set(false);
          this.toast.error(error?.error?.message ?? 'ثبت خواهان‌ها انجام نشد.');
        },
      });
  }

  private seedPlaintiffs() {
    // در لایحه، ارائه‌دهنده همان کاربر است و باید در سند ثبت شود.
    const user = this.auth.user();
    if (!user?.nationalCode) return;
    this.plaintiffs.set([
      {
        key: user.nationalCode,
        nationalCode: user.nationalCode,
        firstName: user.firstName ?? '',
        lastName: user.lastName ?? '',
        companyName: '',
        legalId: '',
        registrationNumber: '',
        fullName: user.fullName,
        mobile: user.mobile ?? '',
        isSelf: true,
        type: 'NaturalIranian',
      },
    ]);
  }

  openPlaintiffModal() {
    this.plaintiffForm.reset({ type: 'NaturalIranian', nationalCode: '', companyName: '', legalId: '', registrationNumber: '' });
    this.plaintiffError.set('');
    this.plaintiffModalOpen.set(true);
  }

  closePlaintiffModal() {
    this.plaintiffModalOpen.set(false);
    this.plaintiffSearching.set(false);
  }

  addPlaintiff() {
    if (this.plaintiffForm.controls.type.value === 'LegalIranian') {
      this.addLegalPlaintiff();
      return;
    }

    const code = this.plaintiffForm.controls.nationalCode.value.trim();
    this.plaintiffError.set('');

    if (!/^\d{10}$/.test(code)) {
      this.plaintiffError.set('کد ملی باید ۱۰ رقم باشد.');
      return;
    }
    if (this.plaintiffs().some((p) => p.key === code)) {
      this.plaintiffError.set('این کد ملی قبلاً به خواهان‌ها اضافه شده است.');
      return;
    }

    this.plaintiffSearching.set(true);
    this.api.lookupUser(code).subscribe({
      next: (res) => {
        this.plaintiffSearching.set(false);
        if (!res.found) {
          this.plaintiffError.set(
            'این کد ملی در سامانه ثبت نشده است؛ ابتدا باید در سامانه ثبت‌نام کند.',
          );
          return;
        }
        if (!res.verified) {
          this.plaintiffError.set('احراز هویت این کد ملی در سامانه تکمیل نشده است.');
          return;
        }

        if (this.partyKeys('Defendant').has(res.nationalCode)) {
          this.plaintiffError.set(
            'این شخص قبلاً به‌عنوان طرف مقابل ثبت شده و نمی‌تواند خواهان باشد.',
          );
          return;
        }

        const fullName = res.fullName ?? `${res.firstName ?? ''} ${res.lastName ?? ''}`.trim();
        this.plaintiffs.update((items) => [
          ...items,
          {
            key: res.nationalCode,
            nationalCode: res.nationalCode,
            firstName: res.firstName ?? '',
            lastName: res.lastName ?? '',
            companyName: '',
            legalId: '',
            registrationNumber: '',
            fullName,
            mobile: res.mobile ?? '',
            isSelf: false,
            type: 'NaturalIranian',
          },
        ]);
        this.plaintiffModalOpen.set(false);
        this.toast.success(`«${fullName}» به خواهان‌ها اضافه شد.`);
      },
      error: (error) => {
        this.plaintiffSearching.set(false);
        this.plaintiffError.set(error?.error?.message ?? 'بررسی کد ملی انجام نشد.');
      },
    });
  }

  /** افزودن خواهانِ شخص حقوقی (شرکت، مؤسسه و …) با شناسه ملی ۱۱ رقمی. */
  private addLegalPlaintiff() {
    const companyName = this.plaintiffForm.controls.companyName.value.trim();
    const legalId = this.plaintiffForm.controls.legalId.value.trim();
    const registrationNumber = this.plaintiffForm.controls.registrationNumber.value.trim();
    this.plaintiffError.set('');

    if (companyName.length < 2) {
      this.plaintiffError.set('نام شخص حقوقی را وارد کنید.');
      return;
    }
    if (!/^\d{11}$/.test(legalId)) {
      this.plaintiffError.set('شناسه ملی شخص حقوقی باید ۱۱ رقم باشد.');
      return;
    }
    if (this.plaintiffs().some((p) => p.key === legalId)) {
      this.plaintiffError.set('این شناسه ملی قبلاً به خواهان‌ها اضافه شده است.');
      return;
    }
    if (this.parties().some((p) => p.legalId === legalId)) {
      this.plaintiffError.set('این شخص قبلاً به‌عنوان طرف مقابل ثبت شده و نمی‌تواند خواهان باشد.');
      return;
    }

    this.plaintiffs.update((items) => [
      ...items,
      {
        key: legalId,
        nationalCode: '',
        firstName: '',
        lastName: '',
        companyName,
        legalId,
        registrationNumber,
        fullName: companyName,
        mobile: '',
        isSelf: false,
        type: 'LegalIranian',
      },
    ]);
    this.plaintiffModalOpen.set(false);
    this.toast.success(`«${companyName}» به خواهان‌ها اضافه شد.`);
  }

  /** انتخاب خواهان از مخاطبین ذخیره‌شده؛ سپس همان اعتبارسنجی کد ملی انجام می‌شود. */
  pickPlaintiffFromContact(id: string) {
    const contact = this.contactPlaintiffs().find((c) => c.id === id);
    if (!contact?.nationalCode) return;
    this.plaintiffForm.controls.nationalCode.setValue(contact.nationalCode);
    this.addPlaintiff();
  }

  removePlaintiff(key: string) {
    this.plaintiffs.update((items) => items.filter((p) => p.key !== key));
  }

  plaintiffIsSelf(nationalCode: string) {
    return this.auth.user()?.nationalCode === nationalCode;
  }

  /** خواسته‌ها و موضوعات شکایت در همان درخواست ذخیره‌سازی می‌شوند (بدون تغییر مرحله). */
  private claimsPayload(): SaveClaim[] {
    return this.claims().map((claim) => ({
      subject: claim.subject,
      description: claim.description || null,
      isFinancial: claim.isFinancial,
      isProperty: claim.isProperty,
      costType: claim.costType,
      amount: claim.amount,
      documents: claim.documents,
    }));
  }

  /** موضوع سند: در شکوائیه از موضوع‌های شکایت، در بقیه از موضوع‌های گام اول ساخته می‌شود. */
  private documentSubject(fallback: string): string {
    if (this.kind() === 'Shekvaieh') {
      const titles = this.complaintSubjects()
        .map((item) => item.subject.trim())
        .filter(Boolean);
      if (titles.length) return titles.join('، ');
    }

    if (this.subjects().length) return this.subjects().join('، ');
    return fallback;
  }

  private complaintSubjectsPayload(): SaveComplaintSubject[] {
    return this.complaintSubjects().map((subject) => ({
      subject: subject.subject,
      crimeDate: subject.crimeDate ? jalaliInputToIso(subject.crimeDate) : null,
      provinceId: subject.provinceId,
      cityId: subject.cityId,
      place: subject.place || null,
      financialLoss: subject.financialLoss,
    }));
  }

  private toSaveParty(p: PartyDraft): SaveParty {
    return {
      role: p.role,
      type: p.type,
      firstName: p.firstName || null,
      lastName: p.lastName || null,
      companyName: p.companyName || null,
      nationalCode: p.nationalCode || null,
      legalId: p.legalId || null,
      registrationNumber: p.registrationNumber || null,
      registrationDate: jalaliInputToIso(p.registrationDate),
      gender: p.gender || null,
      birthDate: jalaliInputToIso(p.birthDate),
      fatherName: p.fatherName || null,
      job: p.job || null,
      mobile: p.mobile || null,
      provinceId: p.provinceId,
      cityId: p.cityId,
      address: p.address || null,
      repFirstName: p.repFirstName || null,
      repLastName: p.repLastName || null,
      repNationalCode: p.repNationalCode || null,
      repGender: p.repGender || null,
      repBirthDate: jalaliInputToIso(p.repBirthDate),
      repFatherName: p.repFatherName || null,
      repMobile: p.repMobile || null,
      repAddress: p.repAddress || null,
    };
  }

  private mapLookupMode(label: string): string {
    return label.includes('بایگانی') ? 'ArchiveNumber' : 'FileNumber';
  }

  private mapCategory(label: string): string {
    return label.includes('خانواده') ? 'Family' : 'GeneralCivil';
  }

  checkWithAi() {
    if (this.contentLength() < 30) {
      this.toast.info('برای بررسی هوشمند، متن درخواست را کامل‌تر بنویسید.');
      return;
    }
    this.toast.info('دستیار هوشمند در حال بررسی متن است؛ نتیجه در نسخه نمایشی فعال نیست.');
  }

  backToContacts() {
    const id = this.requestId();
    if (id)
      void this.router.navigate(['/requests', id, 'wizard', 2], {
        queryParams: { view: 'form' },
      });
  }

  backToStart() {
    const id = this.requestId();
    void this.router.navigate(['/requests/new', this.kind()], {
      queryParams: id ? { draft: id } : {},
    });
  }

  fileSize(size: number) {
    if (size < 1024) return `${size} بایت`;
    if (size < 1024 * 1024) return `${(size / 1024).toFixed(0)} کیلوبایت`;
    return `${(size / (1024 * 1024)).toFixed(1)} مگابایت`;
  }

  openAgentModal(role: AgentDraft['role'], index: number | null = null) {
    const list =
      role === 'Lawyer'
        ? this.lawyerAgents()
        : role === 'Guardian'
          ? this.guardianAgents()
          : this.representativeAgents();
    const target = index === null ? null : list[index] ?? null;
    this.agentEditTarget.set(target);
    this.agentForm.reset(emptyAgent(role));
    if (target) {
      this.agentForm.patchValue({
        role: target.role,
        firstName: target.firstName,
        lastName: target.lastName,
        job: target.job,
        nationalCode: target.nationalCode,
        mobile: target.mobile,
        licenseNumber: target.licenseNumber,
        relation: target.relation,
        forAllPlaintiffs: target.forAllPlaintiffs,
        plaintiffNationalCodes: target.plaintiffNationalCodes,
      });
    }
    this.agentModalOpen.set(true);
  }

  closeAgentModal() {
    this.agentModalOpen.set(false);
    this.agentEditTarget.set(null);
  }

  onAllPlaintiffsChange() {
    if (this.agentForm.controls.forAllPlaintiffs.value) {
      this.agentForm.controls.plaintiffNationalCodes.setValue([]);
    }
  }

  toggleAgentPlaintiff(nationalCode: string) {
    if (this.agentForm.controls.forAllPlaintiffs.value) return;
    const current = this.agentForm.controls.plaintiffNationalCodes.value;
    this.agentForm.controls.plaintiffNationalCodes.setValue(
      current.includes(nationalCode)
        ? current.filter((code) => code !== nationalCode)
        : [...current, nationalCode],
    );
  }

  isAgentPlaintiffSelected(nationalCode: string) {
    return this.agentForm.controls.plaintiffNationalCodes.value.includes(nationalCode);
  }

  saveAgent() {
    const value = this.agentForm.getRawValue();
    if (!value.firstName.trim() || !value.lastName.trim()) {
      this.toast.error('نام و نام خانوادگی الزامی است.');
      return;
    }
    if (!/^\d{10}$/.test(value.nationalCode.trim())) {
      this.toast.error('کد ملی باید ۱۰ رقم باشد.');
      return;
    }
    if (this.agentLinkToPlaintiffs() && !value.forAllPlaintiffs && !value.plaintiffNationalCodes.length) {
      this.toast.error('مشخص کنید این مورد برای کدام خواهان‌هاست.');
      return;
    }

    const draft: AgentDraft = {
      role: value.role,
      firstName: value.firstName.trim(),
      lastName: value.lastName.trim(),
      job: value.job.trim(),
      nationalCode: value.nationalCode.trim(),
      mobile: value.mobile.trim(),
      licenseNumber: value.licenseNumber.trim(),
      relation: value.relation.trim(),
      forAllPlaintiffs: this.agentLinkToPlaintiffs() ? value.forAllPlaintiffs : true,
      plaintiffNationalCodes: value.forAllPlaintiffs ? [] : value.plaintiffNationalCodes,
    };

    const target = this.agentEditTarget();
    this.agents.update((items) =>
      target ? items.map((a) => (a === target ? draft : a)) : [...items, draft],
    );
    this.agentModalOpen.set(false);
    this.agentEditTarget.set(null);
  }

  removeAgent(agent: AgentDraft) {
    this.agents.update((items) => items.filter((a) => a !== agent));
  }

  plaintiffNameByCode(code: string) {
    return this.plaintiffs().find((p) => p.nationalCode === code)?.fullName || code;
  }

  agentRoleLabel(role: AgentDraft['role']) {
    switch (role) {
      case 'Lawyer':
        return 'وکیل';
      case 'Guardian':
        return 'قیم';
      default:
        return 'نماینده';
    }
  }

  agentPlaintiffsLabel(agent: AgentDraft) {
    if (agent.forAllPlaintiffs) return 'همهٔ خواهان‌ها';
    const names = agent.plaintiffNationalCodes.map((code) => this.plaintiffNameByCode(code));
    return names.length ? names.join('، ') : 'بدون خواهان';
  }

  openPartyModal(role: 'Defendant' | 'Witness', index: number | null = null) {
    this.partyEditIndex.set(index);
    this.partyForm.reset(emptyParty(role));
    if (index !== null) {
      const existing = this.parties().filter((p) => p.role === role)[index];
      if (existing) {
        this.partyForm.patchValue({
          ...existing,
          role: existing.role,
          type: existing.type,
        });
      }
    }
    this.partyModalOpen.set(true);
  }

  /** پر کردن فرم طرف مقابل از یک مخاطب ذخیره‌شده. */
  pickPartyFromContact(id: string) {
    const contact = this.contactParties().find((c) => c.id === id);
    if (!contact) {
      this.toast.error('این مخاطب قبلاً به‌عنوان خواهان یا طرف مقابل ثبت شده است.');
      return;
    }

    const type: RequestPartyTypeKind =
      contact.kind === 'IranianLegal'
        ? 'LegalIranian'
        : contact.kind === 'ForeignNatural'
          ? 'NaturalForeign'
          : 'NaturalIranian';

    this.partyForm.patchValue({
      type,
      firstName: contact.firstName ?? '',
      lastName: contact.lastName ?? '',
      companyName: contact.companyName ?? '',
      nationalCode: contact.nationalCode ?? '',
      legalId: contact.fidaCode ?? '',
      registrationNumber: contact.registrationNumber ?? '',
      registrationDate: contact.registrationDate
        ? isoToJalaliInput(contact.registrationDate)
        : '',
      gender: contact.gender ?? '',
      birthDate: contact.birthDate ? isoToJalaliInput(contact.birthDate) : '',
      fatherName: contact.fatherName ?? '',
      job: contact.job ?? '',
      mobile: contact.mobile ?? '',
      provinceId: contact.provinceId ?? null,
      cityId: contact.cityId ?? null,
      address: contact.address ?? '',
    });
  }

  closePartyModal() {
    this.partyModalOpen.set(false);
  }

  saveParty() {
    const value = this.partyForm.getRawValue();
    const role = value.role;
    const index = this.partyEditIndex();

    // مشتکی‌عنهٔ مجهول الهویه: بدون نیاز به مشخصات ثبت می‌شود.
    if (value.unknownIdentity && role === 'Defendant' && this.kind() === 'Shekvaieh') {
      const unknown: PartyDraft = {
        ...emptyParty('Defendant'),
        unknownIdentity: true,
        firstName: 'مجهول الهویه',
        lastName: '',
        nationalCode: '',
        mobile: '',
      };

      this.parties.update((items) => {
        if (index === null) return [...items, unknown];
        const roleItems = items.filter((p) => p.role === role);
        const target = roleItems[index];
        return items.map((p) => (p === target ? unknown : p));
      });
      this.partyModalOpen.set(false);
      return;
    }

    const draft = value as unknown as PartyDraft;

    if (draft.type !== 'LegalIranian') {
      if (!draft.firstName.trim() || !draft.lastName.trim() || !draft.nationalCode.trim()) {
        this.toast.error('نام، نام خانوادگی و کد ملی الزامی است.');
        return;
      }
    } else if (!draft.companyName.trim() || !draft.legalId.trim()) {
      this.toast.error('نام و شناسه ملی شخص حقوقی الزامی است.');
      return;
    }

    // یک شخص نمی‌تواند هم‌زمان خواهان و طرف مقابل باشد (و نه تکراری در یک نقش).
    const key = this.partyKeyOf(draft);
    if (key) {
      if (this.plaintiffs().some((p) => p.nationalCode === key)) {
        this.toast.error('این شخص قبلاً به‌عنوان خواهان ثبت شده و نمی‌تواند طرف مقابل باشد.');
        return;
      }

      const roleItems = this.parties().filter((p) => p.role === role);
      const target = index === null ? null : roleItems[index];
      const duplicate = this.parties().some(
        (p) => p !== target && this.partyKeyOf(p) === key,
      );
      if (duplicate) {
        this.toast.error('این شخص قبلاً در لیست طرف مقابل ثبت شده است.');
        return;
      }
    }

    this.parties.update((items) => {
      if (index === null) {
        return [...items, draft];
      }
      const roleItems = items.filter((p) => p.role === role);
      const target = roleItems[index];
      return items.map((p) => (p === target ? draft : p));
    });
    this.partyModalOpen.set(false);
  }

  removeParty(role: 'Defendant' | 'Witness', index: number) {
    const roleItems = this.parties().filter((p) => p.role === role);
    const target = roleItems[index];
    this.parties.update((items) => items.filter((p) => p !== target));
  }

  openClaimModal(index: number | null = null) {
    this.claimEditIndex.set(index);
    this.claimDocuments.set([]);
    this.claimIsFinancial.set(true);
    this.claimIsProperty.set(false);
    this.claimForm.reset({
      subject: '',
      description: '',
      costType: 'Fixed',
      amount: null,
    });
    if (index !== null) {
      const existing = this.claims()[index];
      if (existing) {
        this.claimForm.patchValue({
          subject: existing.subject,
          description: existing.description,
          costType: existing.costType,
          amount: existing.amount,
        });
        this.claimIsFinancial.set(existing.isFinancial);
        this.claimIsProperty.set(existing.isProperty);
        this.claimDocuments.set([...existing.documents]);
        this.syncClaimCostType();
      }
    }
    this.claimModalOpen.set(true);
  }

  closeClaimModal() {
    this.claimModalOpen.set(false);
  }

  /** آیا این عنوان در فهرست موضوعات مدیریت موجود است؟ */
  hasClaimSubject(title: string): boolean {
    return this.claimSubjects().some((subject) => subject.title === title);
  }

  /** با انتخاب موضوع، تیک‌های مالی/ملکی و منضمات اجباری از تعریف مدیریت اعمال می‌شوند. */
  onClaimSubjectChange() {
    const title = this.claimForm.controls.subject.value;
    const subject = this.claimSubjects().find((item) => item.title === title);

    if (!subject) {
      this.claimIsFinancial.set(true);
      this.claimIsProperty.set(false);
      this.claimDocuments.set([]);
      this.syncClaimCostType();
      return;
    }

    this.claimIsFinancial.set(subject.isFinancial);
    this.claimIsProperty.set(subject.isProperty);
    this.claimDocuments.set([...subject.documents]);
    this.syncClaimCostType();
  }

  /** «نوع هزینه» را با گزینه‌های مجاز موضوع جاری هم‌تراز می‌کند. */
  private syncClaimCostType() {
    if (!this.claimIsFinancial() && !this.claimIsProperty()) {
      this.claimForm.controls.costType.setValue('None');
      this.claimForm.controls.amount.setValue(null);
      return;
    }

    const options = this.claimCostOptionsFor(this.claimIsFinancial(), this.claimIsProperty());
    const current = this.claimForm.controls.costType.value;
    if (!options.some((type) => type.value === current)) {
      this.claimForm.controls.costType.setValue(options[0]?.value ?? 'Fixed');
    }
  }

  saveClaim() {
    const value = this.claimForm.getRawValue();
    if (!value.subject.trim()) {
      this.toast.error('موضوع خواسته را انتخاب کنید.');
      return;
    }
    if (!value.description.trim()) {
      this.toast.error('توضیحات خواسته را وارد کنید.');
      return;
    }

    const isFinancial = this.claimIsFinancial();
    const isProperty = this.claimIsProperty();

    let costType: ClaimDraft['costType'];
    let amount = value.amount;
    if (!isFinancial && !isProperty) {
      costType = 'None';
      amount = null;
    } else {
      const options = this.claimCostOptionsFor(isFinancial, isProperty);
      costType = options.some((type) => type.value === value.costType)
        ? (value.costType as ClaimDraft['costType'])
        : (options[0].value as ClaimDraft['costType']);
    }

    const draft: ClaimDraft = {
      subject: value.subject,
      description: value.description,
      isFinancial,
      isProperty,
      costType,
      amount,
      documents: [...this.claimDocuments()],
    };

    const index = this.claimEditIndex();
    this.claims.update((items) => {
      if (index === null) {
        return [...items, draft];
      }
      return items.map((item, i) => (i === index ? draft : item));
    });
    this.claimModalOpen.set(false);
  }

  removeClaim(index: number) {
    this.claims.update((items) => items.filter((_, i) => i !== index));
  }

  /** خلاصهٔ نوع خواسته برای نمایش در کارت. */
  claimTypeSummary(claim: ClaimDraft): string {
    if (claim.costType === 'None') return 'بدون مبلغ';
    return CLAIM_COST_TYPES.find((type) => type.value === claim.costType)?.label ?? '';
  }

  openComplaintModal(index: number | null = null) {
    this.complaintEditIndex.set(index);
    this.complaintForm.reset({
      subject: '',
      crimeDate: '',
      provinceId: null,
      cityId: null,
      place: '',
      financialLoss: null,
    });
    if (index !== null) {
      const existing = this.complaintSubjects()[index];
      if (existing) {
        this.complaintForm.patchValue(existing);
      }
    }
    this.complaintModalOpen.set(true);
  }

  closeComplaintModal() {
    this.complaintModalOpen.set(false);
  }

  saveComplaintSubject() {
    const value = this.complaintForm.getRawValue();
    if (!value.subject.trim()) {
      this.toast.error('موضوع شکایت را انتخاب کنید.');
      return;
    }
    if (!value.crimeDate.trim() || !jalaliInputToIso(value.crimeDate)) {
      this.toast.error('تاریخ وقوع جرم را به شکل ۱۴۰۵/۰۹/۱۳ وارد کنید.');
      return;
    }
    if (!value.place.trim()) {
      this.toast.error('محل وقوع جرم را وارد کنید.');
      return;
    }

    const draft: ComplaintDraft = {
      subject: value.subject,
      crimeDate: value.crimeDate,
      provinceId: value.provinceId,
      cityId: value.cityId,
      place: value.place,
      financialLoss: value.financialLoss,
    };

    const index = this.complaintEditIndex();
    this.complaintSubjects.update((items) => {
      if (index === null) {
        return [...items, draft];
      }
      return items.map((item, i) => (i === index ? draft : item));
    });
    this.complaintModalOpen.set(false);
  }

  removeComplaintSubject(index: number) {
    this.complaintSubjects.update((items) => items.filter((_, i) => i !== index));
  }

  /** افزودن یک موضوع به فهرست موضوع‌های سند. */
  addSubject(value: string) {
    const title = (value ?? '').trim();
    if (!title) {
      this.toast.error('یک موضوع انتخاب کنید.');
      return;
    }
    if (this.subjects().includes(title)) {
      this.toast.info('این موضوع قبلاً اضافه شده است.');
      return;
    }
    this.subjects.update((items) => [...items, title]);
    this.persistSubjects();
  }

  removeSubject(index: number) {
    this.subjects.update((items) => items.filter((_, i) => i !== index));
    this.persistSubjects();
  }

  /** موضوع‌ها تا زمان ذخیرهٔ نهایی در نشست مرورگر نگه داشته می‌شوند تا با رفرش از دست نروند. */
  private subjectsKey(id: string | null = this.requestId()): string {
    return `adliran.subjects.${id ?? 'new-' + this.kind()}`;
  }

  private persistSubjects() {
    try {
      sessionStorage.setItem(this.subjectsKey(), JSON.stringify(this.subjects()));
    } catch {
      // نادیده گرفتن خطای دسترسی به حافظهٔ مرورگر
    }
  }

  private restoreSubjects(id: string | null = this.requestId()): string[] {
    try {
      const raw = sessionStorage.getItem(this.subjectsKey(id));
      const value = raw ? (JSON.parse(raw) as unknown) : null;
      return Array.isArray(value) ? value.filter((item): item is string => typeof item === 'string') : [];
    } catch {
      return [];
    }
  }

  onCaseProvinceChange(value: string) {
    this.caseForm.patchValue({ provinceId: value ? Number(value) : null, cityId: null });
  }

  onCaseCityChange(value: string) {
    this.caseForm.patchValue({ cityId: value ? Number(value) : null });
  }

  onPoliceProvinceChange(value: string) {
    this.caseForm.patchValue({ policeProvinceId: value ? Number(value) : null, policeCityId: null });
  }

  onPoliceCityChange(value: string) {
    this.caseForm.patchValue({ policeCityId: value ? Number(value) : null });
  }

  onPartyProvinceChange(value: string) {
    this.partyForm.patchValue({ provinceId: value ? Number(value) : null, cityId: null });
  }

  onPartyCityChange(value: string) {
    this.partyForm.patchValue({ cityId: value ? Number(value) : null });
  }

  onComplaintProvinceChange(value: string) {
    this.complaintForm.patchValue({ provinceId: value ? Number(value) : null, cityId: null });
  }

  onComplaintCityChange(value: string) {
    this.complaintForm.patchValue({ cityId: value ? Number(value) : null });
  }

  fa(value: number | string | null | undefined) {
    return toPersianDigits(value ?? '');
  }
}
