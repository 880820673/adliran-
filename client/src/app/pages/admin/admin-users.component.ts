import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { AdminUser } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { FaNumberPipe, JalaliPipe } from '../../shared/pipes';

type ModalKind = 'role' | 'password' | null;

@Component({
  selector: 'app-admin-users',
  imports: [FormsModule, IconComponent, JalaliPipe, FaNumberPipe],
  templateUrl: './admin-users.component.html',
  styleUrl: './admin-users.component.scss',
})
export class AdminUsersComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  readonly auth = inject(AuthService);

  readonly items = signal<AdminUser[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = 20;
  readonly loading = signal(true);
  readonly search = signal('');
  readonly role = signal('');

  readonly selected = signal<AdminUser | null>(null);
  readonly modal = signal<ModalKind>(null);
  readonly selectedRole = signal('Citizen');
  readonly newPassword = signal('');
  readonly confirmPassword = signal('');
  readonly busy = signal(false);

  readonly roleOptions = [
    { value: '', label: 'همه نقش‌ها' },
    { value: 'Citizen', label: 'شهروند' },
    { value: 'OfficeManager', label: 'کارشناس دفتر' },
    { value: 'Admin', label: 'مدیر سامانه' },
  ];

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize)));
  readonly rangeStart = computed(() => (this.total() === 0 ? 0 : (this.page() - 1) * this.pageSize + 1));
  readonly rangeEnd = computed(() => Math.min(this.page() * this.pageSize, this.total()));

  private searchTimer?: ReturnType<typeof setTimeout>;

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    this.api.adminUsers({ search: this.search(), role: this.role(), page: this.page(), pageSize: this.pageSize }).subscribe({
      next: (result) => {
        this.items.set(result.items);
        this.total.set(result.total);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت فهرست کاربران انجام نشد.');
      },
    });
  }

  onSearch(value: string) {
    this.search.set(value);
    this.page.set(1);
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.load(), 350);
  }

  setRoleFilter(value: string) {
    this.role.set(value);
    this.page.set(1);
    this.load();
  }

  goPage(page: number) {
    this.page.set(Math.min(Math.max(1, page), this.totalPages()));
    this.load();
  }

  isSelf(user: AdminUser) {
    return this.auth.user()?.id === user.id;
  }

  openRole(user: AdminUser) {
    this.selected.set(user);
    this.selectedRole.set(user.role);
    this.modal.set('role');
  }

  openPassword(user: AdminUser) {
    this.selected.set(user);
    this.newPassword.set('');
    this.confirmPassword.set('');
    this.modal.set('password');
  }

  closeModal() {
    this.modal.set(null);
    this.selected.set(null);
    this.busy.set(false);
  }

  saveRole() {
    const user = this.selected();
    if (!user) return;
    if (user.role === this.selectedRole()) {
      this.toast.info('نقش انتخابی با نقش فعلی کاربر یکسان است.');
      return;
    }

    this.busy.set(true);
    this.api.adminUpdateUserRole(user.id, this.selectedRole()).subscribe({
      next: (updated) => {
        this.busy.set(false);
        this.items.update((items) => items.map((item) => (item.id === updated.id ? updated : item)));
        this.toast.success('نقش کاربر با موفقیت تغییر کرد.');
        this.closeModal();
      },
      error: (error) => {
        this.busy.set(false);
        this.toast.error(error?.error?.message ?? 'تغییر نقش کاربر انجام نشد.');
      },
    });
  }

  savePassword() {
    const user = this.selected();
    if (!user) return;
    const password = this.newPassword();
    if (password.length < 6) {
      this.toast.error('رمز عبور باید حداقل ۶ کاراکتر باشد.');
      return;
    }
    if (password !== this.confirmPassword()) {
      this.toast.error('تکرار رمز عبور مطابقت ندارد.');
      return;
    }

    this.busy.set(true);
    this.api.adminResetPassword(user.id, password).subscribe({
      next: () => {
        this.busy.set(false);
        this.toast.success(`رمز عبور ${user.fullName} بازنشانی شد.`);
        this.closeModal();
      },
      error: (error) => {
        this.busy.set(false);
        this.toast.error(error?.error?.message ?? 'بازنشانی رمز عبور انجام نشد.');
      },
    });
  }

  roleClass(role: string) {
    if (role === 'Admin') return 'chip--gold';
    if (role === 'OfficeManager') return 'chip--info';
    return 'chip--neutral';
  }
}
