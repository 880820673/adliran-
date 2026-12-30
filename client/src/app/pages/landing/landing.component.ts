import { Component, DestroyRef, ElementRef, afterNextRender, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { IconComponent } from '../../shared/icon.component';
import { LogoComponent } from '../../shared/logo.component';

interface LandingService {
  icon: string;
  image: string;
  title: string;
  text: string;
  link?: string;
}

interface LandingStep {
  num: string;
  title: string;
  text: string;
  icon: string;
}

interface LandingFeature {
  icon: string;
  title: string;
  text: string;
}

interface LandingFaq {
  question: string;
  answer: string;
}

@Component({
  selector: 'app-landing',
  imports: [RouterLink, IconComponent, LogoComponent],
  templateUrl: './landing.component.html',
  styleUrl: './landing.component.scss',
})
export class LandingComponent {
  private readonly auth = inject(AuthService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly destroyRef = inject(DestroyRef);

  readonly loggedIn = computed(() => !!this.auth.token());
  readonly menuOpen = signal(false);

  constructor() {
    afterNextRender(() => {
      if (typeof IntersectionObserver === 'undefined') return;
      if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;

      const items = this.host.nativeElement.querySelectorAll<HTMLElement>('[data-reveal]');
      items.forEach((el) => el.classList.add('reveal-ready'));

      const observer = new IntersectionObserver(
        (entries) => {
          for (const entry of entries) {
            if (!entry.isIntersecting) continue;
            entry.target.classList.add('is-revealed');
            observer.unobserve(entry.target);
          }
        },
        { threshold: 0.12, rootMargin: '0px 0px -36px 0px' },
      );
      items.forEach((el) => observer.observe(el));
      this.destroyRef.onDestroy(() => observer.disconnect());
    });
  }

  readonly homeLink = computed(() => {
    switch (this.auth.user()?.role) {
      case 'Admin':
        return '/admin';
      case 'OfficeManager':
        return '/office/pool';
      default:
        return '/dashboard';
    }
  });

  readonly year = new Intl.DateTimeFormat('fa-IR', { year: 'numeric' }).format(new Date());

  readonly services: LandingService[] = [
    {
      icon: 'scale',
      image: '/images/services/dadkhast.jpg',
      title: 'دادخواست',
      text: 'دادخواست بدوی با خواسته‌های متعدد، منضمات اجباری و محاسبهٔ خودکار هزینهٔ دادرسی.',
      link: '/requests/new/Dadkhast',
    },
    {
      icon: 'file-text',
      image: '/images/services/ekharnameh.jpg',
      title: 'اظهارنامه',
      text: 'اظهارنامه با اظهارکننده، مخاطب، نماینده و پیوست‌های منظم، آمادهٔ ارسال به دادگاه.',
      link: '/requests/new/Ekharnameh',
    },
    {
      icon: 'pen',
      image: '/images/services/layeh.jpg',
      title: 'لایحه',
      text: 'ارسال لایحه با اطلاعات پرونده، متن دفاعیه و رای دادگاه به‌صورت پیوست اجباری.',
      link: '/requests/new/Layeh',
    },
    {
      icon: 'shield-check',
      image: '/images/services/shekvaieh.jpg',
      title: 'شکوائیه',
      text: 'ثبت شکوائیه با موضوع‌های متعدد شکایت و امکان معرفی مشتکی‌عنهٔ مجهول‌الهویه.',
      link: '/requests/new/Shekvaieh',
    },
  ];

  readonly steps: LandingStep[] = [
    {
      num: '۰۱',
      title: 'سند را انتخاب کنید',
      text: 'دادخواست، اظهارنامه، لایحه یا شکوائیه را انتخاب و موضوع‌ها را مشخص کنید.',
      icon: 'clipboard',
    },
    {
      num: '۰۲',
      title: 'اطلاعات را تکمیل کنید',
      text: 'طرفین، وکیل، نماینده، قیم، خواسته‌ها و متن سند را در گام‌های راهنما وارد کنید.',
      icon: 'users',
    },
    {
      num: '۰۳',
      title: 'بررسی دفتر قضایی',
      text: 'کارشناس دفتر، سند را بررسی و تأیید می‌کند و هزینهٔ دادرسی اعلام می‌شود.',
      icon: 'shield-check',
    },
    {
      num: '۰۴',
      title: 'امضا و دریافت سند',
      text: 'با کد پیامکی امضا کنید و سند نهایی را به‌صورت آمادهٔ چاپ دریافت کنید.',
      icon: 'file-signature',
    },
  ];

  readonly features: LandingFeature[] = [
    {
      icon: 'file-text',
      title: 'ساختار مطابق دادافزار',
      text: 'قالب اسناد بر اساس رویهٔ دفاتر قضایی طراحی شده تا سند بدون ایراد پذیرفته شود.',
    },
    {
      icon: 'check-circle',
      title: 'اعتبارسنجی گام‌به‌گام',
      text: 'هر گام تا کامل نشدن اطلاعات، اجازهٔ عبور نمی‌دهد و خطاها همان‌جا مشخص می‌شوند.',
    },
    {
      icon: 'credit-card',
      title: 'پرداخت شفاف',
      text: 'هزینهٔ دادرسی و حق‌الوکاله جداگانه نمایش داده می‌شود و رسید در پرونده می‌ماند.',
    },
    {
      icon: 'clock',
      title: 'پیگیری لحظه‌ای',
      text: 'از ثبت تا امضا، وضعیت هر مرحله در کارتابل شما و دفتر قضایی هم‌زمان به‌روز می‌شود.',
    },
  ];

  readonly stats = [
    { value: '۴', label: 'نوع سند قضایی' },
    { value: '۸', label: 'مرحلهٔ ثبت تا امضا' },
    { value: '۲۴/۷', label: 'دسترسی به کارتابل' },
    { value: '۱۰۰٪', label: 'ثبت آنلاین و بدون مراجعه' },
  ];

  readonly faqs: LandingFaq[] = [
    {
      question: 'ثبت آنلاین سند چه مزیتی نسبت به مراجعهٔ حضوری دارد؟',
      answer:
        'اطلاعات را یک‌بار و در محیطی راهنما وارد می‌کنید، خطاهای رایج همان لحظه گرفته می‌شود و سند نهایی آمادهٔ چاپ و ارسال است؛ نیازی به رفت‌وآمد و اصلاح‌های مکرر نیست.',
    },
    {
      question: 'آیا سند پس از ثبت قابل ویرایش است؟',
      answer:
        'تا زمانی که درخواست ارسال نشده باشد، می‌توانید گام‌ها را ویرایش کنید. پس از ارسال، تغییرات از طریق کارتابل دفتر قضایی و درخواست اصلاح انجام می‌شود.',
    },
    {
      question: 'هزینهٔ دادرسی چگونه محاسبه می‌شود؟',
      answer:
        'هزینه بر اساس نوع خواسته و مبلغ آن تعیین و توسط دفتر قضایی تأیید می‌شود؛ مبلغ نهایی پیش از پرداخت به شما نمایش داده می‌شود.',
    },
    {
      question: 'امضای سند چگونه انجام می‌شود؟',
      answer:
        'پس از تأیید دفتر و پرداخت، کد امضا به شمارهٔ همراه شما پیامک می‌شود و در همان صفحه امضا را تأیید می‌کنید.',
    },
    {
      question: 'اگر اطلاعات پرونده را نداشته باشم چه می‌شود؟',
      answer:
        'در گام اطلاعات پرونده می‌توانید شمارهٔ پرونده یا شمارهٔ بایگانی را وارد کنید و در صورت نیاز از راهنمای کنار فرم و مشاور حقوقی هوشمند کمک بگیرید.',
    },
  ];
}
