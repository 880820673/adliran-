import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { ApiService } from '../core/api.service';
import { FileSaveService } from '../core/file-save.service';
import { RequestAgent, RequestDetail, RequestParty } from '../core/models';
import { ToastService } from '../core/toast.service';
import { IconComponent } from './icon.component';
import { JalaliDateTimePipe, JalaliPipe } from './pipes';

interface DocumentRow {
  name: string;
  family: string;
  nationalCode: string;
  codeLabel: string;
  mobile: string;
  father: string;
  job: string;
  address: string;
  relation?: string;
}

interface ReasonItem {
  text: string;
  url?: string;
  isImage?: boolean;
  fileName?: string;
}

interface PartyGroup {
  key: string;
  label: string;
  rows: DocumentRow[];
}

/** پیش‌نمایش رسمی سند (دادخواست، شکوائیه، لایحه، اظهارنامه) برای مرحلهٔ ۳. */
@Component({
  selector: 'app-petition-document',
  imports: [IconComponent, JalaliPipe, JalaliDateTimePipe],
  templateUrl: './petition-document.component.html',
  styleUrl: './petition-document.component.scss',
  host: { '(document:keydown.escape)': 'closeImage()' },
})
export class PetitionDocumentComponent {
  readonly requestId = input.required<string>();
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly fileSave = inject(FileSaveService);

  readonly request = signal<RequestDetail | null>(null);
  readonly loading = signal(true);
  readonly today = new Date().toISOString();

  private readonly faDate = new Intl.DateTimeFormat('fa-IR', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).format(new Date());

  readonly dateLabel = this.faDate;

  constructor() {
    effect(() => {
      const id = this.requestId();
      this.loading.set(true);
      this.api.request(id).subscribe({
        next: (detail) => {
          this.request.set(detail);
          this.loading.set(false);
        },
        error: () => this.loading.set(false),
      });
    });
  }

  readonly plaintiffs = computed(() => {
    const rows = this.partyRows('Plaintiff');
    const req = this.request();
    // در لایحه، ارائه‌دهنده همان کاربر است؛ اگر طرفی ذخیره نشده باشد از مشخصات کاربر پر می‌شود.
    if (!rows.length && req?.kind === 'Layeh') {
      rows.push(this.citizenRow(req));
    }
    return rows;
  });
  readonly defendants = computed(() => this.partyRows('Defendant'));
  readonly witnesses = computed(() => this.partyRows('Witness'));
  readonly lawyers = computed(() => this.agentRows('Lawyer'));
  readonly representatives = computed(() => this.agentRows('Representative'));
  readonly guardians = computed(() => this.agentRows('Guardian'));

  readonly partyGroups = computed<PartyGroup[]>(() => {
    const groups: PartyGroup[] = [
      { key: 'plaintiff', label: this.plaintiffLabel(), rows: this.plaintiffs() },
      { key: 'defendant', label: this.defendantLabel(), rows: this.defendants() },
      { key: 'lawyer', label: 'وکیل', rows: this.lawyers() },
      { key: 'representative', label: 'نماینده', rows: this.representatives() },
      { key: 'guardian', label: 'قیم', rows: this.guardians() },
    ];

    // ردیف‌های خالی وکیل/نماینده/قیم در هیچ سندی نمایش داده نمی‌شوند.
    // لایحه علاوه بر آن، خوانده هم ندارد.
    const kind = this.request()?.kind;
    return groups.filter((group) => {
      if (kind === 'Layeh' && group.key === 'defendant') return false;
      if (
        group.key === 'lawyer' ||
        group.key === 'representative' ||
        group.key === 'guardian'
      ) {
        return group.rows.length > 0;
      }
      return true;
    });

    return groups;
  });

  readonly kind = computed(() => this.request()?.kind ?? 'Ekharnameh');

  readonly title = computed(() => {
    switch (this.request()?.kind) {
      case 'Dadkhast':
        return 'دادخواست بدوی';
      case 'Shekvaieh':
        return 'شکوائیه';
      case 'Ekharnameh':
        return 'اظهارنامه';
      case 'Layeh':
        return 'لایحه خدمات قضایی';
      default:
        return this.request()?.kindLabel ?? 'سند';
    }
  });

  readonly orgLabel = computed(() =>
    this.request()?.kind === 'Layeh' ? 'سامانه خدمات الکترونیک قضائی' : 'قوه قضائیه',
  );

  readonly caseNumber = computed(() =>
    this.request()?.caseInfo?.caseNumber?.trim() || '—',
  );

  readonly archiveNumber = computed(() =>
    this.request()?.caseInfo?.archiveNumber?.trim() || '—',
  );

  readonly filingDate = computed(
    () => this.request()?.submittedAt || this.request()?.createdAt || this.today,
  );

  readonly attachmentsLabel = computed(() => {
    const req = this.request();
    if (!req) return 'ندارد';
    const count =
      req.attachments.length +
      (req.powerOfAttorneyUrl ? 1 : 0) +
      (req.representativeDocUrl ? 1 : 0);
    return count > 0 ? `${this.persianDigits(count.toLocaleString('en-US'))} برگ` : 'ندارد';
  });

  readonly plaintiffLabel = computed(() => {
    const kind = this.request()?.kind;
    if (kind === 'Shekvaieh') return 'شاکی';
    if (kind === 'Layeh') return 'ارائه کننده لایحه';
    if (kind === 'Ekharnameh') return 'اظهارکننده';
    return 'خواهان';
  });

  readonly defendantLabel = computed(() => {
    const kind = this.request()?.kind;
    if (kind === 'Shekvaieh') return 'مشتکی‌عنه';
    if (kind === 'Ekharnameh') return 'مخاطب';
    return 'خوانده';
  });

  readonly addressee = computed(() => {
    const req = this.request();
    if (!req) return 'ریاست محترم دادگاه';
    if (req.caseInfo?.courtName) return `ریاست محترم ${req.caseInfo.courtName}`;
    return req.kind === 'Shekvaieh' ? 'ریاست محترم دادسرا' : 'ریاست محترم دادگاه';
  });

  readonly greeting = computed(() => {
    switch (this.request()?.kind) {
      case 'Dadkhast':
        return 'با سلام احتراماً به استحضار می رساند :';
      case 'Shekvaieh':
        return 'سلام علیکم ،';
      default:
        return 'با سلام و احترام';
    }
  });

  readonly signClosing = computed(() => {
    switch (this.request()?.kind) {
      case 'Dadkhast':
        return 'با تشکر';
      case 'Ekharnameh':
        return 'با تجدید احترام';
      default:
        return '';
    }
  });

  readonly claims = computed(() => {
    const req = this.request();
    if (!req) return [];
    if (req.kind === 'Shekvaieh' && req.complaintSubjects?.length) {
      const subjects = req.complaintSubjects
        .map((item) => {
          const parts = [item.subject];
          const date = this.formatDate(item.crimeDate);
          if (date) parts.push(`تاریخ وقوع جرم: ${date}`);
          const place = [item.provinceName, item.cityName, item.place]
            .filter(Boolean)
            .join(' - ');
          if (place) parts.push(`محل وقوع جرم: ${place}`);
          if (item.financialLoss && item.financialLoss > 0) {
            parts.push(`مبلغ: ${this.formatRial(item.financialLoss)}`);
          }
          return parts.filter(Boolean).join(' — ');
        })
        .filter(Boolean);
      if (subjects.length) return subjects;
    }
    const items = req.claims
      .map((claim) => (claim.description ? `${claim.subject} — ${claim.description}` : claim.subject))
      .filter(Boolean);
    if (!items.length && req.subject) items.push(req.subject);
    if (items.length) return items;
    return req.kind === 'Layeh' ? [] : ['خواسته‌ای ثبت نشده است.'];
  });

  /** عنوان بخش خواسته‌ها مطابق هر نوع سند. */
  readonly claimsLabel = computed(() => {
    switch (this.request()?.kind) {
      case 'Shekvaieh':
        return 'موضوع شکایت';
      case 'Ekharnameh':
        return 'موضوع اظهارنامه';
      case 'Layeh':
        return 'موضوع لایحه';
      default:
        return 'خواسته';
    }
  });

  /** عنوان بخش دلایل مطابق فرم‌های رسمی. */
  readonly reasonsLabel = computed(() => 'دلایل و منضمات');

  readonly courtFeeLabel = computed(() => this.formatRial(this.request()?.courtFee));
  readonly serviceFeeLabel = computed(() => this.formatRial(this.request()?.amount));
  readonly totalPaymentLabel = computed(() =>
    this.formatRial((this.request()?.amount ?? 0) + (this.request()?.courtFee ?? 0)),
  );
  readonly trackingNumberLabel = computed(() => {
    const req = this.request();
    return req?.sakhaTrackingCode || req?.courtFeePaymentCode || '—';
  });
  readonly paidAtLabel = computed(() => {
    const value = this.request()?.paidAt;
    if (!value) return '—';
    const date = this.parseDate(value);
    if (!date) return '—';
    const day = new Intl.DateTimeFormat('fa-IR-u-ca-persian', {
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
    }).format(date);
    const time = new Intl.DateTimeFormat('fa-IR', {
      hour: '2-digit',
      minute: '2-digit',
    }).format(date);
    return `${day} - ${time}`;
  });

  /** مشخصات پروندهٔ مرتبط؛ فقط لایحه این بخش را دارد. */
  readonly caseRows = computed<{ label: string; value: string }[]>(() => {
    const req = this.request();
    if (!req || req.kind !== 'Layeh' || !req.caseInfo) return [];
    const info = req.caseInfo;
    const rows: { label: string; value: string }[] = [];

    if (info.caseNumber) {
      const sub = info.caseSubRow ? ` — ردیف فرعی: ${info.caseSubRow}` : '';
      rows.push({ label: 'شماره پرونده', value: `${info.caseNumber}${sub}` });
    }
    if (info.archiveNumber) {
      rows.push({ label: 'شماره بایگانی', value: info.archiveNumber });
    }
    const place = [info.provinceName, info.cityName].filter(Boolean).join('، ');
    if (place) {
      rows.push({ label: 'محل', value: place });
    }
    if (info.courtName) {
      rows.push({ label: 'مرجع قضایی', value: info.courtName });
    }
    return rows;
  });

  readonly caseRowsText = computed(() =>
    this.caseRows()
      .map((row) => `${row.label}: ${row.value}`)
      .join('؛ '),
  );

  readonly reasons = computed<ReasonItem[]>(() => {
    const req = this.request();
    if (!req) return [];
    const items: ReasonItem[] = [];
    if (req.powerOfAttorneyUrl) {
      items.push({
        text: 'وکالت‌نامه',
        url: this.api.fileUrl(req.powerOfAttorneyUrl),
        isImage: this.isImageUrl(req.powerOfAttorneyUrl),
      });
    }
    if (req.representativeDocUrl) {
      items.push({
        text: 'مدارک نمایندگی',
        url: this.api.fileUrl(req.representativeDocUrl),
        isImage: this.isImageUrl(req.representativeDocUrl),
      });
    }
    for (const file of req.attachments) {
      items.push({
        text: file.title?.trim() || file.fileName,
        url: this.api.fileUrl(file.url),
        isImage: file.contentType?.startsWith('image/') || this.isImageUrl(file.fileName),
        fileName: file.fileName,
      });
    }
    // گواهان و مطلعان در سند، بخشی از دلایل شمرده می‌شوند.
    for (const witness of this.witnesses()) {
      const name = `${witness.name} ${witness.family}`.trim().replace(/^—\s*/, '');
      const code = witness.nationalCode ? ` — ${witness.codeLabel} ${witness.nationalCode}` : '';
      items.push({ text: `گواه: ${name || 'بدون نام'}${code}` });
    }
    if (req.otherDocuments) {
      for (const part of req.otherDocuments.split(/[\n،؛;]+/)) {
        const text = part.trim();
        if (text) items.push({ text });
      }
    }
    if (req.expertOpinionRequested) {
      items.push({ text: 'درخواست ارجاع موضوع به کارشناس' });
    }
    return items.length ? items : [{ text: 'مدارک و مستندات پیوست' }];
  });

  readonly reasonsText = computed(() => this.reasons().map((item) => item.text).join('؛ '));

  readonly signers = computed(() => {
    const names = this.plaintiffs()
      .map((row) => `${row.name} ${row.family}`.trim())
      .filter((name) => name && name !== '—');
    const fallback = this.request()?.citizen.fullName;
    return names.length ? names : [fallback || '—'];
  });

  readonly contentText = computed(() => this.plainText(this.request()?.content));

  readonly imageModal = signal<ReasonItem | null>(null);

  openImage(item: ReasonItem): void {
    if (item.isImage && item.url) this.imageModal.set(item);
  }

  closeImage(): void {
    this.imageModal.set(null);
  }

  /** دانلود تصویر مدال با پرسیدن مسیر ذخیره. */
  downloadImage(): void {
    const image = this.imageModal();
    if (!image?.url) return;
    const fileName = image.fileName || this.fileSave.fileNameFromUrl(image.url, 'image');
    void this.fileSave.save(image.url, fileName);
  }

  /** دانلود هر مدرک فهرست دلایل با پرسیدن مسیر ذخیره. */
  downloadItem(item: ReasonItem): void {
    if (!item.url) return;
    const fileName = item.fileName || this.fileSave.fileNameFromUrl(item.url, 'document');
    void this.fileSave.save(item.url, fileName);
  }

  print(): void {
    window.print();
  }

  copy(value: string | null | undefined, label = 'مقدار'): void {
    const text = (value ?? '').trim();
    if (!text || text === '—') return;
    this.writeClipboard(text).then(
      () => this.toast.success(`${label} کپی شد.`),
      () => this.toast.error('کپی انجام نشد.'),
    );
  }

  copyDocument(): void {
    const req = this.request();
    if (!req) return;

    const lines: string[] = [
      this.title(),
      `کد رهگیری: ${req.trackingCode}`,
      `تاریخ تقدیم: ${this.dateLabel}`,
      '',
      'مشخصات:',
    ];

    for (const group of this.partyGroups()) {
      for (const row of group.rows) {
        const parts = [`${row.name} ${row.family}`.trim()];
        if (row.nationalCode) parts.push(`${row.codeLabel} ${row.nationalCode}`);
        if (row.mobile) parts.push(`تماس ${row.mobile}`);
        if (row.father && row.father !== '—') parts.push(`نام پدر ${row.father}`);
        if (row.address && row.address !== '—') parts.push(`آدرس ${row.address}`);
        if (row.relation) parts.push(row.relation);
        lines.push(`${group.label}: ${parts.join(' · ')}`);
      }
    }

    for (const info of this.caseRows()) {
      lines.push(`${info.label}: ${info.value}`);
    }

    lines.push('', this.claimsLabel() + ':');
    this.claims().forEach((item, index) => lines.push(`${index + 1}. ${item}`));

    lines.push('', this.reasonsLabel() + ':');
    this.reasons().forEach((item) => {
      lines.push(`- ${item.text}${item.url ? ` (${item.url})` : ''}`);
    });

    lines.push('', this.addressee(), 'با سلام و احترام،');
    if (this.contentText()) lines.push(this.contentText());
    lines.push('', 'با تجدید احترام', ...this.signers(), `تاریخ: ${this.faDate}`);

    this.writeClipboard(lines.join('\n')).then(
      () => this.toast.success('متن سند کپی شد.'),
      () => this.toast.error('کپی سند انجام نشد.'),
    );
  }

  /** ردیف ارائه‌دهندهٔ لایحه از مشخصات کاربر ثبت‌کننده. */
  private citizenRow(req: RequestDetail): DocumentRow {
    const parts = (req.citizen.fullName ?? '').trim().split(/\s+/).filter(Boolean);

    return {
      name: parts[0] || '—',
      family: parts.slice(1).join(' ') || '—',
      nationalCode: req.citizen.nationalCode ?? '',
      codeLabel: 'کد ملی',
      mobile: req.citizen.mobile ?? '',
      father: req.citizen.fatherName || '—',
      job: req.citizen.job || '—',
      address: req.citizen.address || '—',
    };
  }

  private partyRows(role: string): DocumentRow[] {    const req = this.request();
    if (!req) return [];
    return req.parties.filter((party) => party.role === role).map((party) => this.partyRow(party, req));
  }

  private agentRows(role: string): DocumentRow[] {
    return (this.request()?.agents ?? [])
      .filter((agent) => agent.role === role)
      .map((agent) => this.agentRow(agent));
  }

  private partyRow(party: RequestParty, req: RequestDetail): DocumentRow {
    const isCitizen = !!party.nationalCode && party.nationalCode === req.citizen.nationalCode;
    const isLegal = party.type === 'LegalIranian';
    return {
      name: (isLegal ? party.companyName : party.firstName) || '—',
      family: isLegal ? '—' : party.lastName || '—',
      nationalCode:
        party.nationalCode ||
        (isLegal ? party.legalId : null) ||
        (isCitizen ? req.citizen.nationalCode : null) ||
        '',
      codeLabel: isLegal ? 'شناسه ملی' : 'کد ملی',
      mobile: party.mobile || (isCitizen ? req.citizen.mobile : null) || '',
      father: party.fatherName || (isCitizen ? req.citizen.fatherName : null) || '—',
      job: party.job || (isCitizen ? req.citizen.job : null) || '—',
      address: party.address || (isCitizen ? req.citizen.address : null) || '—',
    };
  }

  private agentRow(agent: RequestAgent): DocumentRow {
    return {
      name: agent.firstName || '—',
      family: agent.lastName || '—',
      nationalCode: agent.nationalCode || '',
      codeLabel: 'کد ملی',
      mobile: agent.mobile || '',
      father: '—',
      job: agent.job || agent.roleLabel || '—',
      address: '—',
      relation: this.agentRelation(agent),
    };
  }

  /** متن «به وکالت/نمایندگی/قیمومتِ کدام خواهان» برای ردیف وکیل، نماینده یا قیم. */
  private agentRelation(agent: RequestAgent): string {
    const preposition =
      agent.role === 'Lawyer' ? 'به وکالت' : agent.role === 'Representative' ? 'به نمایندگی' : 'به قیمومت';

    const plaintiffs = this.plaintiffs()
      .map((row) => ({ code: row.nationalCode, name: `${row.name} ${row.family}`.trim() }))
      .filter((row) => row.name && row.name !== '—');

    if (agent.forAllPlaintiffs) {
      const names = plaintiffs.map((row) => row.name).join('، ');
      return names ? `${preposition} تمام خواهان‌ها (${names})` : `${preposition} تمام خواهان‌ها`;
    }

    const names = agent.plaintiffNationalCodes
      .map((code) => plaintiffs.find((row) => row.code === code)?.name ?? '')
      .filter(Boolean);

    return names.length ? `${preposition} خواهان: ${names.join('، ')}` : `${preposition} خواهان`;
  }

  private persianDigits(value: string): string {
    const digits = '۰۱۲۳۴۵۶۷۸۹';
    return value.replace(/\d/g, (digit) => digits[Number(digit)]);
  }

  private formatRial(value: number | null | undefined): string {
    if (value === null || value === undefined || value <= 0) return '—';
    return `${this.persianDigits(value.toLocaleString('en-US'))} ریال`;
  }

  private parseDate(value?: string | null): Date | null {
    if (!value) return null;
    const date = new Date(/(?:Z|[+-]\d{2}:?\d{2})$/i.test(value) ? value : `${value}Z`);
    return Number.isNaN(date.getTime()) ? null : date;
  }

  private formatDate(value?: string | null): string {
    const date = this.parseDate(value);
    if (!date) return '';
    return new Intl.DateTimeFormat('fa-IR-u-ca-persian', {
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
    }).format(date);
  }

  private isImageUrl(value?: string | null): boolean {
    return /\.(jpe?g|png|webp|gif|bmp)$/i.test(value ?? '');
  }

  private plainText(html?: string | null): string {
    if (!html) return '';
    const div = document.createElement('div');
    div.innerHTML = html;
    return (div.textContent ?? '').replace(/\s+/g, ' ').trim();
  }

  private writeClipboard(text: string): Promise<void> {
    const fallback = () =>
      new Promise<void>((resolve, reject) => {
        const area = document.createElement('textarea');
        area.value = text;
        area.style.position = 'fixed';
        area.style.opacity = '0';
        document.body.appendChild(area);
        area.select();
        const ok = document.execCommand('copy');
        document.body.removeChild(area);
        ok ? resolve() : reject(new Error('copy failed'));
      });

    if (navigator.clipboard?.writeText) {
      return navigator.clipboard.writeText(text).catch(fallback);
    }
    return fallback();
  }
}
