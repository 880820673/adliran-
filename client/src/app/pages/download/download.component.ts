import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { InstallPromptService } from '../../core/install-prompt.service';
import { IconComponent } from '../../shared/icon.component';
import { LogoComponent } from '../../shared/logo.component';

type Platform = 'android' | 'ios' | 'windows';

interface DownloadPlatform {
  id: Platform;
  title: string;
  short: string;
  icon: string;
  subtitle: string;
  action: string;
  features: string[];
  steps: string[];
}

function detectDevice(): Platform | 'other' {
  const ua = navigator.userAgent;
  if (/iphone|ipad|ipod/i.test(ua) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1)) {
    return 'ios';
  }
  if (/android/i.test(ua)) {
    return 'android';
  }
  if (/windows/i.test(ua)) {
    return 'windows';
  }
  return 'other';
}

/** صفحهٔ دانلود اپلیکیشن: انتخاب پلتفرم و نصب PWA روی اندروید، iOS و ویندوز. */
@Component({
  selector: 'app-download',
  imports: [RouterLink, IconComponent, LogoComponent],
  templateUrl: './download.component.html',
  styleUrl: './download.component.scss',
})
export class DownloadComponent {
  readonly prompt = inject(InstallPromptService);
  readonly device = detectDevice();
  readonly openGuide = signal<Platform | null>(null);

  readonly platforms: DownloadPlatform[] = [
    {
      id: 'android',
      title: 'اندروید',
      short: 'اندروید',
      icon: 'android',
      subtitle: 'اندروید ۸ و بالاتر • کروم یا مرورگرهای کرومیوم',
      action: 'نصب روی اندروید',
      features: ['آیکون روی صفحهٔ اصلی', 'به‌روزرسانی خودکار', 'بدون نیاز به Google Play'],
      steps: [
        'این صفحه را با مرورگر کروم باز کنید و روی دکمهٔ «نصب روی اندروید» بزنید؛ سپس در پنجرهٔ بازشده گزینهٔ «نصب» را تأیید کنید.',
        'اگر پنجرهٔ نصب باز نشد، از منوی سه‌نقطهٔ کروم (بالای صفحه) گزینهٔ «نصب برنامه» یا «افزودن به صفحهٔ اصلی» را انتخاب کنید.',
        'پس از چند لحظه، آیکون «عدل برتر» روی صفحهٔ اصلی گوشی ساخته می‌شود و برنامه از همان‌جا تمام‌صفحه باز می‌شود.',
      ],
    },
    {
      id: 'ios',
      title: 'آیفون و آیپد (iOS)',
      short: 'آیفون و آیپد',
      icon: 'apple',
      subtitle: 'iOS 15 و بالاتر • مرورگر سافاری',
      action: 'نصب روی آیفون یا آیپد',
      features: ['آیکون روی صفحهٔ اصلی', 'اجرای تمام‌صفحه', 'بدون نیاز به App Store'],
      steps: [
        'این صفحه را در مرورگر سافاری باز کنید (در آیفون و آیپد فقط سافاری امکان نصب دارد).',
        'روی دکمهٔ اشتراک‌گذاری (مربع با فلش رو به بالا) در نوار پایین مرورگر بزنید.',
        'در منوی بازشده گزینهٔ «افزودن به صفحهٔ اصلی» (Add to Home Screen) و سپس «افزودن» را انتخاب کنید.',
        'آیکون «عدل برتر» روی صفحهٔ اصلی اضافه می‌شود و برنامه به‌صورت تمام‌صفحه اجرا می‌شود.',
      ],
    },
    {
      id: 'windows',
      title: 'ویندوز',
      short: 'ویندوز',
      icon: 'windows',
      subtitle: 'ویندوز ۱۰ و ۱۱ • کروم یا مایکروسافت اج',
      action: 'نصب روی ویندوز',
      features: ['میان‌بر روی دسکتاپ و منوی استارت', 'پنجرهٔ مستقل برنامه', 'به‌روزرسانی خودکار'],
      steps: [
        'این صفحه را با مرورگر کروم یا مایکروسافت اج باز کنید و روی دکمهٔ «نصب روی ویندوز» بزنید؛ اگر پنجرهٔ نصب باز نشد، ادامهٔ مراحل زیر را انجام دهید.',
        'روی آیکون نصب در سمت راست نوار آدرس بزنید؛ یا از منوی سه‌نقطهٔ مرورگر گزینهٔ «نصب برنامه (Install app)» را انتخاب کنید.',
        'در پنجرهٔ بازشده روی «نصب» بزنید؛ میان‌بر «عدل برتر» روی دسکتاپ و منوی استارت ساخته می‌شود.',
      ],
    },
  ];

  async install(platform: Platform): Promise<void> {
    if (platform === 'ios') {
      this.openGuide.set('ios');
      return;
    }
    if (this.prompt.canInstall()) {
      await this.prompt.promptInstall();
      return;
    }
    this.openGuide.set(platform);
  }
}
