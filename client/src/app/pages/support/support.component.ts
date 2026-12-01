import { Component, signal } from '@angular/core';
import { IconComponent } from '../../shared/icon.component';

@Component({
  selector: 'app-support',
  imports: [IconComponent],
  styleUrl: './support.component.scss',
  template: `
    <div class="support-page content">
      <header class="page-head">
        <div>
          <h1>پشتیبانی</h1>
          <p>در سریع‌ترین زمان ممکن پاسخگوی سؤالات شما هستیم.</p>
        </div>
      </header>

      <div class="support-grid">
        <article class="support-card card">
          <span class="support-card__icon"><app-icon name="phone" [size]="20" /></span>
          <h2>تماس تلفنی</h2>
          <p>همه روزه از ۸ صبح تا ۸ شب</p>
          <a href="tel:02158983200" class="support-card__value" dir="ltr">۰۲۱-۵۸۹۸۳۲۰۰</a>
        </article>
        <article class="support-card card">
          <span class="support-card__icon"><app-icon name="message" [size]="20" /></span>
          <h2>پیام و تیکت</h2>
          <p>پاسخ حداکثر تا ۲۴ ساعت کاری</p>
          <span class="support-card__value">ثبت تیکت پشتیبانی</span>
        </article>
        <article class="support-card card">
          <span class="support-card__icon"><app-icon name="clock" [size]="20" /></span>
          <h2>ساعات پاسخگویی</h2>
          <p>شنبه تا چهارشنبه</p>
          <span class="support-card__value">۸:۰۰ تا ۲۰:۰۰</span>
        </article>
      </div>

      <section class="card faq">
        <header class="faq__head">
          <h2>سؤالات متداول</h2>
        </header>
        @for (item of faqs; track item.q; let i = $index) {
          <details class="faq__item">
            <summary (click)="toggle(i)">
              {{ item.q }}
              <app-icon [name]="open() === i ? 'chevron-down' : 'chevron-left'" [size]="16" />
            </summary>
            <p>{{ item.a }}</p>
          </details>
        }
      </section>
    </div>
  `,
})
export class SupportComponent {
  readonly open = signal<number | null>(null);
  readonly faqs = [
    {
      q: 'تفاوت اظهارنامه و دادخواست چیست؟',
      a: 'اظهارنامه یک سند رسمی برای اعلام یا مطالبه موضوع حقوقی پیش از طرح دعواست، در حالی که دادخواست درخواست رسمی طرح دعوا در مرجع قضایی است.',
    },
    {
      q: 'پس از پرداخت هزینه، درخواست من چه زمانی بررسی می‌شود؟',
      a: 'درخواست بلافاصله در کارتابل مدیر دفتر قضایی قرار می‌گیرد و معمولاً بین ۱ تا ۳ روز کاری بررسی می‌شود.',
    },
    {
      q: 'آیا می‌توانم درخواست خود را ویرایش کنم؟',
      a: 'تا زمانی که درخواست در وضعیت «در حال تکمیل» باشد، می‌توانید مراحل را ادامه دهید. پس از ارسال به دفتر، ویرایش از طریق تیکت پشتیبانی انجام می‌شود.',
    },
  ];

  toggle(index: number) {
    this.open.set(this.open() === index ? null : index);
  }
}
