import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import {
  Attachment,
  Contact,
  Lookups,
  RequestDetail,
  RequestKind,
} from '../../core/models';
import { KIND_LABEL } from '../../core/request-kinds';
import { ToastService } from '../../core/toast.service';
import { ContactModalComponent } from '../../shared/contact-modal.component';
import { IconComponent } from '../../shared/icon.component';
import { FaNumberPipe } from '../../shared/pipes';

@Component({
  selector: 'app-request-wizard',
  imports: [ReactiveFormsModule, RouterLink, ContactModalComponent, IconComponent, FaNumberPipe],
  templateUrl: './request-wizard.component.html',
  styleUrl: './request-wizard.component.scss',
})
export class RequestWizardComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly destroyRef = inject(DestroyRef);
  readonly auth = inject(AuthService);

  readonly kind = signal<RequestKind>('Ekharnameh');
  readonly step = signal(1);
  readonly requestId = signal<string | null>(null);
  readonly request = signal<RequestDetail | null>(null);
  readonly lookups = signal<Lookups | null>(null);
  readonly allContacts = signal<Contact[]>([]);
  readonly selectedIds = signal<string[]>([]);
  readonly attachments = signal<Attachment[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly uploading = signal(false);
  readonly uploadingDoc = signal(false);
  readonly docName = signal('');
  readonly showTip = signal(true);
  readonly contactModalOpen = signal(false);
  readonly contactIndex = signal(1);
  readonly dropdownOpen = signal(false);
  readonly dragActive = signal(false);
  readonly step1Submitted = signal(false);
  readonly step3Submitted = signal(false);

  readonly applicantForm = this.fb.nonNullable.group({
    applicantType: ['Self', Validators.required],
    officeCode: [''],
    noOfficeCode: [false],
    powerOfAttorneyUrl: [''],
    representativeDocUrl: [''],
  });

  readonly contentForm = this.fb.nonNullable.group({
    subject: ['', Validators.required],
    content: ['', [Validators.required, Validators.maxLength(10000)]],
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

  readonly contentLength = computed(() => this.contentForm.controls.content.value.length);

  readonly applicantType = computed(() => this.applicantForm.controls.applicantType.value);

  ngOnInit() {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params) => {
      const kindParam = params.get('kind');
      const id = params.get('id');

      if (kindParam) {
        this.kind.set(kindParam as RequestKind);
        this.step.set(1);
        const draft = this.route.snapshot.queryParamMap.get('draft');
        if (draft) {
          this.requestId.set(draft);
          this.loadRequest(draft, true);
        } else {
          this.requestId.set(null);
          this.request.set(null);
          this.resetStepOne();
        }
        this.loadLookups();
        this.loadContacts();
        this.loading.set(false);
        return;
      }

      if (id) {
        this.requestId.set(id);
        const step = Number(params.get('step') ?? 2);
        this.step.set(step === 3 ? 3 : 2);
        this.loadLookups();
        this.loadContacts();
        this.loadRequest(id, false);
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

  private loadRequest(id: string, forStepOne: boolean) {
    this.loading.set(true);
    this.api.request(id).subscribe({
      next: (detail) => {
        this.loading.set(false);
        this.request.set(detail);
        this.kind.set(detail.kind);
        this.selectedIds.set(detail.contacts.map((contact) => contact.id));
        this.attachments.set(detail.attachments);
        this.contentForm.patchValue({
          subject: detail.subject ?? '',
          content: detail.content ?? '',
        });
        this.applicantForm.patchValue({
          applicantType: detail.applicantType,
          officeCode: detail.officeCode ?? '',
          noOfficeCode: !detail.officeCode,
          powerOfAttorneyUrl: detail.powerOfAttorneyUrl ?? '',
          representativeDocUrl: detail.representativeDocUrl ?? '',
        });

        if (!forStepOne && detail.status !== 'Draft') {
          void this.router.navigate(['/requests', detail.id]);
        }
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت اطلاعات درخواست انجام نشد.');
      },
    });
  }

  private resetStepOne() {
    this.applicantForm.reset({
      applicantType: 'Self',
      officeCode: '',
      noOfficeCode: false,
      powerOfAttorneyUrl: '',
      representativeDocUrl: '',
    });
    this.contentForm.reset({ subject: '', content: '' });
    this.selectedIds.set([]);
    this.attachments.set([]);
    this.docName.set('');
    this.step1Submitted.set(false);
    this.step3Submitted.set(false);
  }

  submitStepOne() {
    this.step1Submitted.set(true);
    const value = this.applicantForm.getRawValue();

    if (!value.applicantType) {
      this.toast.error('نوع درخواست‌کننده را انتخاب کنید.');
      return;
    }

    if (value.applicantType === 'Lawyer' && !value.powerOfAttorneyUrl) {
      this.toast.error('برای درخواست به‌عنوان وکیل، تصویر وکالت‌نامه را بارگذاری کنید.');
      return;
    }

    if (value.applicantType === 'Representative' && !value.representativeDocUrl) {
      this.toast.error('برای درخواست به‌عنوان نماینده، فایل نمایندگی را بارگذاری کنید.');
      return;
    }

    if (!value.noOfficeCode && value.officeCode && !/^\d{4}$/.test(value.officeCode)) {
      this.toast.error('کد دفتر معرف باید ۴ رقم باشد.');
      return;
    }

    if (this.requestId()) {
      void this.router.navigate(['/requests', this.requestId(), 'wizard', 2]);
      return;
    }

    this.saving.set(true);
    this.api
      .createRequest({
        kind: this.kind(),
        applicantType: value.applicantType,
        officeCode: value.noOfficeCode ? undefined : value.officeCode || undefined,
        powerOfAttorneyUrl: value.powerOfAttorneyUrl || undefined,
        representativeDocUrl: value.representativeDocUrl || undefined,
      })
      .subscribe({
        next: (detail) => {
          this.saving.set(false);
          this.requestId.set(detail.id);
          this.request.set(detail);
          this.toast.success(`${this.kindLabel()} جدید ایجاد شد. اطلاعات مخاطبین را وارد کنید.`);
          void this.router.navigate(['/requests', detail.id, 'wizard', 2]);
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
        this.docName.set(attachment.fileName);
        if (this.applicantForm.controls.applicantType.value === 'Lawyer') {
          this.applicantForm.controls.powerOfAttorneyUrl.setValue(attachment.url);
        } else {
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
        void this.router.navigate(['/requests', id, 'wizard', 3]);
      },
      error: (error) => {
        this.saving.set(false);
        this.toast.error(error?.error?.message ?? 'ثبت مخاطبین انجام نشد.');
      },
    });
  }

  onFiles(files: FileList | null) {
    if (!files?.length) return;
    for (const file of Array.from(files)) {
      if (file.size > 5 * 1024 * 1024) {
        this.toast.error(`حجم فایل «${file.name}» بیشتر از ۵ مگابایت است.`);
        continue;
      }
      if (!/\.(jpg|jpeg|png|pdf)$/i.test(file.name)) {
        this.toast.error(`فرمت فایل «${file.name}» مجاز نیست.`);
        continue;
      }
      this.uploading.set(true);
      this.api.upload(file).subscribe({
        next: (attachment) => {
          this.uploading.set(false);
          this.attachments.update((items) => [...items, attachment]);
        },
        error: (error) => {
          this.uploading.set(false);
          this.toast.error(error?.error?.message ?? 'بارگذاری فایل انجام نشد.');
        },
      });
    }
  }

  onFileInput(event: Event) {
    const input = event.target as HTMLInputElement;
    this.onFiles(input.files);
    input.value = '';
  }

  onDrop(event: DragEvent) {
    event.preventDefault();
    this.dragActive.set(false);
    this.onFiles(event.dataTransfer?.files ?? null);
  }

  removeAttachment(id: string) {
    this.attachments.update((items) => items.filter((item) => item.id !== id));
  }

  saveContent() {
    this.step3Submitted.set(true);
    if (this.contentForm.invalid) {
      this.toast.error('موضوع و محتوای درخواست را تکمیل کنید.');
      return;
    }

    const id = this.requestId();
    if (!id) return;

    const value = this.contentForm.getRawValue();
    this.saving.set(true);
    this.api
      .saveContent(id, {
        subject: value.subject,
        content: value.content,
        attachmentIds: this.attachments().map((item) => item.id),
      })
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.toast.success('اطلاعات درخواست تکمیل شد. لطفاً اطلاعات را بررسی و پرداخت را انجام دهید.');
          void this.router.navigate(['/requests', id]);
        },
        error: (error) => {
          this.saving.set(false);
          this.toast.error(error?.error?.message ?? 'ثبت محتوا انجام نشد.');
        },
      });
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
    if (id) void this.router.navigate(['/requests', id, 'wizard', 2]);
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
}
