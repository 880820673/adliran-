import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { Lookups, BaleLinkCode, BaleStatus } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import {
  isValidIranMobile,
  nationalCodeValidator,
  postalCodeValidator,
} from '../../core/validators';
import { IconComponent } from '../../shared/icon.component';
import { JalaliDateInputComponent } from '../../shared/jalali-date-input.component';
import { LogoComponent } from '../../shared/logo.component';

@Component({
  selector: 'app-profile',
  imports: [ReactiveFormsModule, IconComponent, LogoComponent, JalaliDateInputComponent, RouterLink],
  templateUrl: './profile.component.html',
  styleUrl: './profile.component.scss',
})
export class ProfileComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly toast = inject(ToastService);

  readonly lookups = signal<Lookups | null>(null);
  readonly loading = signal(false);
  readonly submitted = signal(false);
  readonly selectedProvince = signal<number | null>(null);
  readonly bale = signal<BaleStatus | null>(null);
  readonly baleCode = signal<BaleLinkCode | null>(null);
  readonly baleBusy = signal(false);
  readonly mobile = computed(() => this.auth.user()?.mobile ?? '');
  readonly mobileValid = computed(() => isValidIranMobile(this.mobile()));
  readonly cities = computed(
    () => this.lookups()?.provinces.find((p) => p.id === this.selectedProvince())?.cities ?? [],
  );

  readonly form = this.fb.group({
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    nationalCode: ['', [nationalCodeValidator]],
    fatherName: [''],
    job: [''],
    gender: [''],
    birthDate: [''],
    provinceId: [null as number | null, Validators.required],
    cityId: [null as number | null, Validators.required],
    address: ['', Validators.required],
    postalCode: ['', [postalCodeValidator]],
  });

  ngOnInit() {
    this.loadBaleStatus();

    const user = this.auth.user();
    if (user) {
      this.form.patchValue({
        firstName: user.firstName,
        lastName: user.lastName,
        nationalCode: user.nationalCode ?? '',
        fatherName: user.fatherName ?? '',
        job: user.job ?? '',
        gender: user.gender ?? '',
        birthDate: user.birthDate ? user.birthDate.split('T')[0] : '',
        provinceId: user.provinceId ?? null,
        cityId: user.cityId ?? null,
        address: user.address ?? '',
        postalCode: user.postalCode ?? '',
      });
      this.selectedProvince.set(user.provinceId ?? null);
    }

    this.api.lookups().subscribe({
      next: (lookups) => {
        this.lookups.set(lookups);
        if (this.selectedProvince()) {
          const currentCity = this.form.controls.cityId.value;
          if (!currentCity) return;
        }
      },
      error: () => this.toast.error('دریافت اطلاعات استان‌ها با خطا مواجه شد.'),
    });

    this.auth.loadMe().subscribe({
      next: (fresh) => {
        this.form.patchValue({
          firstName: fresh.firstName,
          lastName: fresh.lastName,
          nationalCode: fresh.nationalCode ?? '',
          fatherName: fresh.fatherName ?? '',
          job: fresh.job ?? '',
          gender: fresh.gender ?? '',
          birthDate: fresh.birthDate ? fresh.birthDate.split('T')[0] : '',
          provinceId: fresh.provinceId ?? null,
          cityId: fresh.cityId ?? null,
          address: fresh.address ?? '',
          postalCode: fresh.postalCode ?? '',
        });
        this.selectedProvince.set(fresh.provinceId ?? null);
      },
      error: () => undefined,
    });
  }

  onProvinceChange() {
    const value = this.form.controls.provinceId.value;
    this.selectedProvince.set(value);
    this.form.controls.cityId.setValue(null);
  }

  save() {
    this.submitted.set(true);
    if (this.form.invalid) {
      this.toast.error('لطفاً فیلدهای الزامی را تکمیل کنید.');
      return;
    }

    const value = this.form.getRawValue();

    if (value.birthDate && new Date(value.birthDate) > new Date()) {
      this.toast.error('تاریخ تولد نمی‌تواند بعد از امروز باشد.');
      return;
    }

    this.loading.set(true);
    this.api
      .saveProfile({
        firstName: value.firstName ?? '',
        lastName: value.lastName ?? '',
        nationalCode: value.nationalCode ?? undefined,
        fatherName: value.fatherName ?? undefined,
        job: value.job ?? undefined,
        gender: value.gender ?? undefined,
        birthDate: value.birthDate || null,
        address: value.address ?? undefined,
        postalCode: value.postalCode ?? undefined,
        provinceId: value.provinceId,
        cityId: value.cityId,
      })
      .subscribe({
        next: (user) => {
          this.loading.set(false);
          this.auth.updateUser(user);
          this.toast.success('اطلاعات کاربری با موفقیت تکمیل شد.');
          const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
          const safeReturn =
            returnUrl && returnUrl.startsWith('/') && !returnUrl.startsWith('//') && !returnUrl.startsWith('/login')
              ? returnUrl
              : null;
          void this.router.navigateByUrl(
            safeReturn ?? (user.role === 'OfficeManager' ? '/cartable' : '/dashboard'),
          );
        },
        error: (error) => {
          this.loading.set(false);
          this.toast.error(error?.error?.message ?? 'ذخیره اطلاعات انجام نشد.');
        },
      });
  }

  cancel() {
    void this.router.navigate([this.auth.user()?.isProfileComplete ? '/dashboard' : '/login']);
  }

  loadBaleStatus() {
    if (!this.auth.token()) return;
    this.api.baleStatus().subscribe({
      next: (status) => this.bale.set(status),
      error: () => undefined,
    });
  }

  requestBaleLink() {
    this.baleBusy.set(true);
    this.api.baleLinkCode().subscribe({
      next: (code) => {
        this.baleBusy.set(false);
        this.baleCode.set(code);
      },
      error: (error) => {
        this.baleBusy.set(false);
        this.toast.error(error?.error?.message ?? 'دریافت کد اتصال انجام نشد.');
      },
    });
  }

  refreshBale() {
    this.baleBusy.set(true);
    this.api.baleStatus().subscribe({
      next: (status) => {
        this.baleBusy.set(false);
        this.bale.set(status);
        if (status.linked) {
          this.baleCode.set(null);
          this.toast.success('حساب بله شما با موفقیت متصل شد.');
        } else {
          this.toast.info('هنوز اتصالی ثبت نشده است. کد را در بله برای بازو ارسال کنید.');
        }
      },
      error: (error) => {
        this.baleBusy.set(false);
        this.toast.error(error?.error?.message ?? 'بررسی وضعیت اتصال انجام نشد.');
      },
    });
  }

  unlinkBale() {
    this.baleBusy.set(true);
    this.api.baleUnlink().subscribe({
      next: () => {
        this.baleBusy.set(false);
        this.baleCode.set(null);
        this.bale.update((status) => (status ? { ...status, linked: false, linkedAt: undefined } : status));
        this.toast.success('اتصال حساب از بله قطع شد.');
      },
      error: (error) => {
        this.baleBusy.set(false);
        this.toast.error(error?.error?.message ?? 'قطع اتصال انجام نشد.');
      },
    });
  }

  copyBaleCode() {
    const code = this.baleCode()?.code;
    if (!code) return;
    if (!navigator.clipboard) {
      this.toast.error('مرورگر از کپی خودکار پشتیبانی نمی‌کند. کد را دستی یادداشت کنید.');
      return;
    }
    navigator.clipboard
      .writeText(code)
      .then(() => this.toast.success('کد اتصال کپی شد.'))
      .catch(() => this.toast.error('کپی کد انجام نشد. کد را دستی یادداشت کنید.'));
  }
}
