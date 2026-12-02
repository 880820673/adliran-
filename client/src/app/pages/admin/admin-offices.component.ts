import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ApiService } from '../../core/api.service';
import { AdminOffice } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { FaNumberPipe, JalaliPipe } from '../../shared/pipes';

interface OfficeForm {
  firstName: string;
  lastName: string;
  mobile: string;
  nationalCode: string;
  address: string;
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
  readonly form = signal<OfficeForm>({ firstName: '', lastName: '', mobile: '', nationalCode: '', address: '' });
  readonly busy = signal(false);
  readonly editing = signal(false);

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
      nationalCode: office.nationalCode ?? '',
      address: office.address ?? '',
    });
    this.editing.set(true);
  }

  closeModal() {
    this.editing.set(false);
    this.selected.set(null);
    this.busy.set(false);
  }

  patch(field: keyof OfficeForm, value: string) {
    this.form.update((current) => ({ ...current, [field]: value }));
  }

  save() {
    const office = this.selected();
    if (!office) return;
    const form = this.form();
    if (!form.firstName.trim() || !form.lastName.trim()) {
      this.toast.error('نام و نام خانوادگی مدیر دفتر را وارد کنید.');
      return;
    }

    this.busy.set(true);
    this.api
      .adminUpdateOffice(office.id, {
        firstName: form.firstName.trim(),
        lastName: form.lastName.trim(),
        mobile: form.mobile.trim(),
        nationalCode: form.nationalCode.trim() || undefined,
        address: form.address.trim() || undefined,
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
