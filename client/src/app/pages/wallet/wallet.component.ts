import { Component, inject } from '@angular/core';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { TomanPipe } from '../../shared/pipes';

@Component({
  selector: 'app-wallet',
  imports: [IconComponent, TomanPipe],
  styleUrl: './wallet.component.scss',
  template: `
    <div class="wallet-page content">
      <header class="page-head">
        <div>
          <h1>کیف پول</h1>
          <p>موجودی و تراکنش‌های کیف پول خود را مدیریت کنید.</p>
        </div>
      </header>

      <section class="wallet-hero card">
        <div class="wallet-hero__text">
          <span class="wallet-hero__icon"><app-icon name="wallet" [size]="24" /></span>
          <div>
            <small>موجودی فعلی کیف پول</small>
            <strong>{{ 0 | toman }}</strong>
          </div>
        </div>
        <button type="button" class="btn btn--primary" (click)="topUp()">
          <app-icon name="plus" [size]="17" />
          افزایش موجودی
        </button>
      </section>

      <section class="card transactions">
        <header class="transactions__head">
          <h2>تراکنش‌های اخیر</h2>
          <span class="chip chip--neutral">۰ تراکنش</span>
        </header>
        <div class="empty-state">
          <span class="empty-state__icon"><app-icon name="credit-card" [size]="24" /></span>
          <h2>هنوز تراکنشی ثبت نشده است</h2>
          <p>پس از پرداخت هزینه خدمات، تراکنش‌ها در این بخش نمایش داده می‌شوند.</p>
        </div>
      </section>
    </div>
  `,
})
export class WalletComponent {
  private readonly toast = inject(ToastService);

  topUp() {
    this.toast.info('درگاه پرداخت در نسخه نمایشی فعال نیست.');
  }
}
