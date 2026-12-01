import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { Lookups } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { LogoComponent } from '../../shared/logo.component';
import { JalaliPipe } from '../../shared/pipes';

@Component({
  selector: 'app-profile',
  imports: [ReactiveFormsModule, IconComponent, LogoComponent, JalaliPipe],
  templateUrl: './profile.component.html',
  styleUrl: './profile.component.scss',
})
export class ProfileComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  readonly lookups = signal<Lookups | null>(null);
  readonly loading = signal(false);
  readonly submitted = signal(false);
  readonly selectedProvince = signal<number | null>(null);
  readonly cities = computed(
    () => this.lookups()?.provinces.find((p) => p.id === this.selectedProvince())?.cities ?? [],
  );

  readonly form = this.fb.group({
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    nationalCode: ['', [Validators.pattern(/^\d{10}$/)]],
    fatherName: [''],
    gender: [''],
    birthDate: [''],
    provinceId: [null as number | null, Validators.required],
    cityId: [null as number | null, Validators.required],
    address: [''],
    postalCode: [''],
  });

  ngOnInit() {
    const user = this.auth.user();
    if (user) {
      this.form.patchValue({
        firstName: user.firstName,
        lastName: user.lastName,
        nationalCode: user.nationalCode ?? '',
        fatherName: user.fatherName ?? '',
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
    this.loading.set(true);
    this.api
      .saveProfile({
        firstName: value.firstName ?? '',
        lastName: value.lastName ?? '',
        nationalCode: value.nationalCode ?? undefined,
        fatherName: value.fatherName ?? undefined,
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
          void this.router.navigate([user.role === 'OfficeManager' ? '/cartable' : '/dashboard']);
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

  get birthDateLabel() {
    const value = this.form.controls.birthDate.value;
    return value ? null : '';
  }
}
