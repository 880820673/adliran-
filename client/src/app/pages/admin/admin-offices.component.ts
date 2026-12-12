import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ApiService } from '../../core/api.service';
import { AdminOffice, Province } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { FaNumberPipe, JalaliPipe } from '../../shared/pipes';

interface OfficeForm {
  firstName: string;
  lastName: string;
  mobile: string;
  password: string;
  nationalCode: string;
  officeCode: string;
  address: string;
  provinceId: number | null;
  cityId: number | null;
}

@Component({
  selector: 'app-admin-offices',
  imports: [IconComponent, JalaliPipe, FaNumberPipe],
  templateUrl: './admin-offices.component.html',
  styleUrl: './admin-offices.component.scss',
})
export class AdminOfficesComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly items = signal<AdminOffice[]>([]);
  readonly loading = signal(true);
  readonly search = signal('');

  readonly selected = signal<AdminOffice | null>(null);
  readonly provinces = signal<Province[]>([]);
  readonly form = signal<OfficeForm>({
    firstName: '',
    lastName: '',
    mobile: '',
    password: '',
    nationalCode: '',
    officeCode: '',
    address: '',
    provinceId: null,
    cityId: null,
  });
  readonly cities = computed(() => {
    const provinceId = this.form().provinceId;
    return this.provinces().find((province) => province.id === provinceId)?.cities ?? [];
  });
  readonly busy = signal(false);
  readonly editing = signal(false);
  readonly creating = signal(false);
  readonly showPassword = signal(false);

  readonly totals = computed(() => {
    const items = this.items();
    return {
      offices: items.length,
      requests: items.reduce((sum, item) => sum + item.requestsCount, 0),
      active: items.reduce((sum, item) => sum + item.activeRequests, 0),
      tickets: items.reduce((sum, item) => sum + item.openTickets, 0),
    };
  });

  private searchTimer?: ReturnType<typeof setTimeout>;

  ngOnInit() {
    this.load();
    this.api.lookups().subscribe({
      next: (lookups) => this.provinces.set(lookups.provinces),
      error: () => this.toast.error('دریافت فهرست استان‌ها انجام نشد.'),
    });
  }

  load() {
    this.loading.set(true);
    this.api.adminOffices(this.search()).subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت فهرست دفاتر انجام نشد.');
      },
    });
  }

  onSearch(value: string) {
    this.search.set(value);
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.load(), 350);
  }

  openEdit(office: AdminOffice) {
    const [firstName, ...rest] = office.managerName.split(' ');
    this.selected.set(office);
    this.form.set({
      firstName: firstName ?? '',
      lastName: rest.join(' ') || firstName || '',
      mobile: office.mobile,
      password: '',
      nationalCode: office.nationalCode ?? '',
      officeCode: office.officeCode ?? '',
      address: office.address ?? '',
      provinceId: office.provinceId ?? null,
      cityId: office.cityId ?? null,
    });
    this.creating.set(false);
    this.editing.set(true);
  }

  openCreate() {
    this.selected.set(null);
    this.form.set({
      firstName: '',
      lastName: '',
      mobile: '',
      password: '',
      nationalCode: '',
      officeCode: '',
      address: '',
      provinceId: null,
      cityId: null,
    });
    this.creating.set(true);
    this.editing.set(true);
    this.showPassword.set(false);
  }

  closeModal() {
    this.editing.set(false);
    this.creating.set(false);
    this.selected.set(null);
    this.busy.set(false);
  }

  patch(field: keyof OfficeForm, value: string) {
    this.form.update((current) => ({ ...current, [field]: value }));
  }

  setProvince(value: string) {
    const provinceId = value ? Number(value) : null;
    this.form.update((current) => ({ ...current, provinceId, cityId: null }));
  }

  setCity(value: string) {
    const cityId = value ? Number(value) : null;
    this.form.update((current) => ({ ...current, cityId }));
  }

  save() {
    const form = this.form();
    if (!form.firstName.trim() || !form.lastName.trim()) {
      this.toast.error('نام و نام خانوادگی مدیر دفتر را وارد کنید.');
      return;
    }

    if (form.officeCode.trim() && !/^\d{4}$/.test(form.officeCode.trim())) {
      this.toast.error('کد دفتر باید ۴ رقم باشد.');
      return;
    }

    if (this.creating()) {
      if (!form.mobile.trim()) {
        this.toast.error('شماره همراه مدیر دفتر را وارد کنید.');
        return;
      }
      if (form.password.length < 6) {
        this.toast.error('رمز عبور باید حداقل ۶ کاراکتر باشد.');
        return;
      }

      this.busy.set(true);
      this.api
        .adminCreateOffice({
          firstName: form.firstName.trim(),
          lastName: form.lastName.trim(),
          mobile: form.mobile.trim(),
          password: form.password,
          nationalCode: form.nationalCode.trim() || undefined,
          address: form.address.trim() || undefined,
          provinceId: form.provinceId,
          cityId: form.cityId,
          officeCode: form.officeCode.trim() || undefined,
        })
        .subscribe({
          next: (created) => {
            this.busy.set(false);
            this.items.update((items) => [...items, created]);
            this.toast.success('مدیر دفتر جدید با موفقیت اضافه شد.');
            this.closeModal();
          },
          error: (error) => {
            this.busy.set(false);
            this.toast.error(error?.error?.message ?? 'افزودن مدیر دفتر انجام نشد.');
          },
        });
      return;
    }

    const office = this.selected();
    if (!office) return;

    this.busy.set(true);
    this.api
      .adminUpdateOffice(office.id, {
        firstName: form.firstName.trim(),
        lastName: form.lastName.trim(),
        mobile: form.mobile.trim(),
        nationalCode: form.nationalCode.trim() || undefined,
        address: form.address.trim() || undefined,
        provinceId: form.provinceId,
        cityId: form.cityId,
        officeCode: form.officeCode.trim() || undefined,
      })
      .subscribe({
        next: (updated) => {
          this.busy.set(false);
          this.items.update((items) => items.map((item) => (item.id === updated.id ? updated : item)));
          this.toast.success('اطلاعات دفتر با موفقیت ذخیره شد.');
          this.closeModal();
        },
        error: (error) => {
          this.busy.set(false);
          this.toast.error(error?.error?.message ?? 'ذخیره اطلاعات دفتر انجام نشد.');
        },
      });
  }
}
