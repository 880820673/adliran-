import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { environment } from '../../../environments/environment';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { BaleStartResult } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { iranMobileValidator, isValidIranMobile } from '../../core/validators';
import { IconComponent } from '../../shared/icon.component';
import { LogoComponent } from '../../shared/logo.component';

type Mode = 'phone' | 'code' | 'password';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink, IconComponent, LogoComponent],
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss',
})
export class LoginComponent {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly toast = inject(ToastService);

  private static readonly MobileKey = 'adliran.mobile';

  readonly mode = signal<Mode>('phone');
  readonly loading = signal(false);
  readonly submitted = signal(false);
  readonly sent = signal(false);
  readonly sentChannel = signal<'bale' | 'demo' | null>(null);
  readonly baleStart = signal<BaleStartResult | null>(null);
  readonly showPassword = signal(false);
  readonly isProduction = environment.production;
  readonly form = this.fb.nonNullable.group({
    mobile: [this.savedMobile(), [Validators.required, iranMobileValidator]],
    code: ['', [Validators.required, Validators.minLength(4)]],
    password: ['', [Validators.required, Validators.minLength(4)]],
    agree: [true, [Validators.requiredTrue]],
  });

  private savedMobile(): string {
    try {
      return localStorage.getItem(LoginComponent.MobileKey) ?? '';
    } catch {
      return '';
    }
  }

  private rememberMobile(mobile: string) {
    try {
      localStorage.setItem(LoginComponent.MobileKey, mobile);
    } catch {
      // Storage may be unavailable in private mode.
    }
  }

  get mobile() {
    return this.form.controls.mobile;
  }

  get code() {
    return this.form.controls.code;
  }

  get password() {
    return this.form.controls.password;
  }

  async submitPhone() {
    this.submitted.set(true);
    if (this.form.controls.mobile.invalid) return;

    if (!this.form.controls.agree.value) {
      this.toast.error('برای ادامه، پذیرش قوانین و مقررات عدل برتر الزامی است.');
      return;
    }

    this.loading.set(true);
    this.auth.requestCode(this.form.controls.mobile.value).subscribe({
      next: (response) => {
        this.loading.set(false);
        this.rememberMobile(this.form.controls.mobile.value);
        this.baleStart.set(null);
        this.sent.set(true);
        this.sentChannel.set(response.channel);
        this.mode.set('code');
        this.submitted.set(false);
        this.toast.success(
          response.channel === 'bale'
            ? 'کد ورود از طریق بله ارسال شد.'
            : 'کد تأیید ارسال شد. کد آزمایشی: ۱۲۳۴۵۶',
        );
      },
      error: (error) => {
        this.loading.set(false);
        this.toast.error(error?.error?.message ?? 'ارسال کد با خطا مواجه شد.');
      },
    });
  }

  startBaleLogin() {
    this.submitted.set(true);

    const mobile = this.form.controls.mobile.value || this.savedMobile();
    if (!isValidIranMobile(mobile)) {
      this.toast.error('شماره همراه را وارد کنید.');
      return;
    }

    this.form.controls.mobile.setValue(mobile);

    if (!this.form.controls.agree.value) {
      this.toast.error('برای ادامه، پذیرش قوانین و مقررات عدل برتر الزامی است.');
      return;
    }

    this.loading.set(true);
    this.api.baleLoginStart(mobile).subscribe({
      next: (result) => {
        this.loading.set(false);
        this.rememberMobile(mobile);
        this.baleStart.set(result);
        this.sent.set(true);
        this.sentChannel.set(result.mode === 'otp' ? 'bale' : null);
        this.mode.set('code');
        this.submitted.set(false);
        this.toast.success(result.message);

        if (result.mode === 'contact' && result.deepLink) {
          window.open(result.deepLink, '_blank', 'noopener');
        }
      },
      error: (error) => {
        this.loading.set(false);
        this.toast.error(error?.error?.message ?? 'ورود با بله انجام نشد.');
      },
    });
  }

  resendCode() {
    if (this.baleStart()) {
      this.startBaleLogin();
      return;
    }

    void this.submitPhone();
  }

  submitCode() {
    this.submitted.set(true);
    if (this.form.controls.code.invalid) return;
    if (!this.form.controls.agree.value) {
      this.toast.error('پذیرش قوانین و مقررات عدل برتر الزامی است.');
      return;
    }

    this.loading.set(true);
    this.auth.verifyCode(this.form.controls.mobile.value, this.form.controls.code.value).subscribe({
      next: (result) => {
        this.loading.set(false);
        if (result.requiresProfile) {
          this.toast.success('برای استفاده از خدمات، اطلاعات خود را تکمیل کنید.');
          void this.router.navigate(['/profile'], {
            queryParams: this.returnUrl() ? { returnUrl: this.returnUrl() } : {},
          });
        } else {
          void this.router.navigateByUrl(this.targetPath(result.user.role));
        }
      },
      error: (error) => {
        this.loading.set(false);
        this.toast.error(error?.error?.message ?? 'کد وارد شده صحیح نیست.');
      },
    });
  }

  submitPassword() {
    this.submitted.set(true);
    if (this.form.controls.mobile.invalid || this.form.controls.password.invalid) return;

    this.loading.set(true);
    this.auth.passwordLogin(this.form.controls.mobile.value, this.form.controls.password.value).subscribe({
      next: (result) => {
        this.loading.set(false);
        void this.router.navigateByUrl(this.targetPath(result.user.role));
      },
      error: (error) => {
        this.loading.set(false);
        this.toast.error(error?.error?.message ?? 'ورود با رمز عبور انجام نشد.');
      },
    });
  }

  useDemoCitizen() {
    this.form.patchValue({ mobile: '09121234567', code: '123456', password: '123456' });
    this.mode.set('phone');
    this.submitted.set(false);
  }

  useDemoManager() {
    this.form.patchValue({ mobile: '09120000000', code: '123456', password: '' });
    this.mode.set('phone');
    this.submitted.set(false);
    this.toast.info('شمارهٔ مدیر دفتر وارد شد؛ دکمهٔ دریافت کد را بزنید (کد آزمایشی: ۱۲۳۴۵۶).');
  }

  useDemoAdmin() {
    this.form.patchValue({ mobile: '09121111111', code: '123456', password: '' });
    this.mode.set('phone');
    this.submitted.set(false);
    this.toast.info('شمارهٔ مدیر سامانه وارد شد؛ دکمهٔ دریافت کد را بزنید (کد آزمایشی: ۱۲۳۴۵۶).');
  }

  private homePath(role: string) {
    if (role === 'Admin') return '/admin';
    if (role === 'OfficeManager') return '/office/pool';
    return '/dashboard';
  }

  private returnUrl(): string | null {
    const url = this.route.snapshot.queryParamMap.get('returnUrl');
    if (!url || !url.startsWith('/') || url.startsWith('//') || url.startsWith('/login')) return null;
    return url;
  }

  private targetPath(role: string): string {
    const returnUrl = this.returnUrl();
    if (returnUrl && (role !== 'Admin' || returnUrl.startsWith('/admin'))) {
      return returnUrl;
    }
    return this.homePath(role);
  }

  changeNumber() {
    this.mode.set('phone');
    this.submitted.set(false);
    this.sentChannel.set(null);
    this.baleStart.set(null);
    this.form.controls.code.reset('');
  }

  setMode(mode: Mode) {
    this.mode.set(mode);
    this.submitted.set(false);
    this.sentChannel.set(null);
    this.baleStart.set(null);
  }

  togglePassword() {
    this.showPassword.update((value) => !value);
  }

  invalidMobileMessage() {
    if (this.mobile.hasError('required')) return 'شماره همراه الزامی است';
    if (this.mobile.hasError('iranMobile')) return 'شماره همراه معتبر نیست؛ نمونه: ۰۹۱۲۱۲۳۴۵۶۷';
    return '';
  }
}

