import { Component, EventEmitter, Input, OnInit, Output, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { Contact, ContactKind, Lookups, SaveContact } from '../core/models';
import { ToastService } from '../core/toast.service';
import { iranMobileValidator, legalIdValidator, nationalCodeValidator } from '../core/validators';
import { IconComponent } from './icon.component';
import { JalaliDateInputComponent } from './jalali-date-input.component';

@Component({
  selector: 'app-contact-modal',
  imports: [ReactiveFormsModule, IconComponent, JalaliDateInputComponent],
  templateUrl: './contact-modal.component.html',
  styleUrl: './contact-modal.component.scss',
})
export class ContactModalComponent implements OnInit {
  @Input({ required: true }) lookups!: Lookups;
  @Input() contact: Contact | null = null;
  @Input() index = 1;
  @Input() open = true;
  @Output() saved = new EventEmitter<Contact>();
  @Output() closed = new EventEmitter<void>();

  private readonly fb = inject(FormBuilder);
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly kind = signal<ContactKind>('IranianNatural');
  readonly loading = signal(false);
  readonly submitted = signal(false);

  readonly form = this.fb.group({
    kind: ['IranianNatural' as ContactKind, Validators.required],
    firstName: [''],
    lastName: [''],
    companyName: [''],
    nationalCode: [''],
    fidaCode: [''],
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
  });

  readonly cities = computed(
    () => this.lookups.provinces.find((p) => p.id === this.form.controls.provinceId.value)?.cities ?? [],
  );

  readonly isLegal = computed(() => this.kind() === 'IranianLegal');
  readonly isForeign = computed(() => this.kind() === 'ForeignNatural');
  readonly isIranian = computed(() => this.kind() === 'IranianNatural');

  get title() {
    return this.contact ? 'ویرایش مخاطب' : 'مخاطبین';
  }

  get kindLabel() {
    return this.lookups.contactKinds.find((item) => item.value === this.kind())?.label ?? '';
  }

  ngOnInit() {
    this.applyValidators('IranianNatural');

    if (this.contact) {
      this.kind.set(this.contact.kind);
      this.applyValidators(this.contact.kind);
      this.form.patchValue({
        kind: this.contact.kind,
        firstName: this.contact.firstName ?? '',
        lastName: this.contact.lastName ?? '',
        companyName: this.contact.companyName ?? '',
        nationalCode: this.contact.nationalCode ?? '',
        fidaCode: this.contact.fidaCode ?? '',
        registrationNumber: this.contact.registrationNumber ?? '',
        registrationDate: this.contact.registrationDate ? this.contact.registrationDate.split('T')[0] : '',
        gender: this.contact.gender ?? '',
        birthDate: this.contact.birthDate ? this.contact.birthDate.split('T')[0] : '',
        fatherName: this.contact.fatherName ?? '',
        job: this.contact.job ?? '',
        mobile: this.contact.mobile ?? '',
        provinceId: this.contact.provinceId ?? null,
        cityId: this.contact.cityId ?? null,
        address: this.contact.address ?? '',
      });
    }
  }

  changeKind(value: string) {
    const kind = value as ContactKind;
    this.kind.set(kind);
    this.form.controls.kind.setValue(kind);
    this.applyValidators(kind);
    this.form.controls.cityId.setValue(null);
  }

  onProvinceChange() {
    this.form.controls.cityId.setValue(null);
  }

  save() {
    this.submitted.set(true);
    if (!this.isValid()) {
      this.toast.error('فیلدهای ستاره‌دار را تکمیل کنید.');
      return;
    }

    const value = this.form.getRawValue();
    const payload: SaveContact = {
      kind: this.kind(),
      firstName: this.clean(value.firstName),
      lastName: this.clean(value.lastName),
      companyName: this.clean(value.companyName),
      nationalCode: this.clean(value.nationalCode),
      fidaCode: this.clean(value.fidaCode),
      registrationNumber: this.clean(value.registrationNumber),
      registrationDate: value.registrationDate || undefined,
      gender: value.gender || undefined,
      birthDate: value.birthDate || undefined,
      fatherName: this.clean(value.fatherName),
      job: this.clean(value.job),
      mobile: this.clean(value.mobile),
      provinceId: value.provinceId,
      cityId: value.cityId,
      address: this.clean(value.address),
    };

    this.loading.set(true);
    const request$ = this.contact
      ? this.api.updateContact(this.contact.id, payload)
      : this.api.createContact(payload);

    request$.subscribe({
      next: (contact) => {
        this.loading.set(false);
        this.toast.success(this.contact ? 'مخاطب ویرایش شد.' : 'مخاطب با موفقیت ثبت شد.');
        this.saved.emit(contact);
      },
      error: (error) => {
        this.loading.set(false);
        this.toast.error(error?.error?.message ?? 'ثبت مخاطب انجام نشد.');
      },
    });
  }

  close() {
    this.closed.emit();
  }

  error(field: 'firstName' | 'lastName' | 'nationalCode' | 'fidaCode' | 'companyName') {
    this.form.controls[field].markAsTouched();
  }

  private isValid(): boolean {
    const value = this.form.getRawValue();
    const mobileOk = this.form.controls.mobile.valid;

    if (this.kind() === 'IranianLegal') {
      return mobileOk && !!value.companyName?.trim() && this.form.controls.nationalCode.valid;
    }

    if (this.kind() === 'ForeignNatural') {
      return (
        mobileOk &&
        !!value.firstName?.trim() &&
        !!value.lastName?.trim() &&
        !!value.fidaCode?.trim()
      );
    }

    return (
      mobileOk &&
      !!value.firstName?.trim() &&
      !!value.lastName?.trim() &&
      this.form.controls.nationalCode.valid
    );
  }

  private applyValidators(kind: ContactKind) {
    const required = [Validators.required];
    this.form.controls.firstName.setValidators(kind === 'IranianLegal' ? [] : required);
    this.form.controls.lastName.setValidators(kind === 'IranianLegal' ? [] : required);
    this.form.controls.companyName.setValidators(kind === 'IranianLegal' ? required : []);

    const nationalCodeValidators =
      kind === 'IranianNatural'
        ? [Validators.required, nationalCodeValidator]
        : kind === 'IranianLegal'
          ? [Validators.required, legalIdValidator]
          : [];
    this.form.controls.nationalCode.setValidators(nationalCodeValidators);

    this.form.controls.fidaCode.setValidators(kind === 'ForeignNatural' ? required : []);
    this.form.controls.mobile.setValidators([iranMobileValidator]);

    Object.values(this.form.controls).forEach((control) => control.updateValueAndValidity({ emitEvent: false }));
  }

  private clean(value?: string | null) {
    return value?.trim() || undefined;
  }
}
