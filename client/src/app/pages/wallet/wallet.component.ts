import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { Wallet } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { FaNumberPipe, JalaliDateTimePipe, TomanPipe } from '../../shared/pipes';

@Component({
  selector: 'app-wallet',
  imports: [FormsModule, IconComponent, TomanPipe, FaNumberPipe, JalaliDateTimePipe],
  styleUrl: './wallet.component.scss',
  template: `
    <div class="wallet-page content">
      <header class="page-head">
        <div>
          <h1>کیف پول</h1>
          <p>موجودی و تراکنش‌های کیف پول خود را مدیریت کنید.</p>
        </div>
        <span class="chip chip--info"><app-icon name="wallet" [size]="14" /> پرداخت امن در سامانه</span>
      </header>

      @if (loading()) {
        <div class="wallet-loading card">
          <span class="wallet-loading__spinner"></span>
          <span>در حال دریافت اطلاعات کیف پول...</span>
        </div>
      } @else {
        <section class="wallet-hero card">
          <div class="wallet-hero__text">
            <span class="wallet-hero__icon"><app-icon name="wallet" [size]="24" /></span>
            <div>
              <small>موجودی فعلی کیف پول</small>
              <strong>{{ balance() | toman }}</strong>
            </div>
          </div>
          <div class="wallet-hero__hint">
            <app-icon name="info" [size]="14" />
            <span>
              می‌توانید هزینهٔ مشاورهٔ هوشمند و هزینهٔ ارسال درخواست به دفتر قضایی را مستقیم از همین موجودی
              پرداخت کنید.
            </span>
          </div>
        </section>

        <section class="card topup">
          <header class="topup__head">
            <div>
              <h2>افزایش موجودی</h2>
              <p>مبلغ مورد نظر را انتخاب یا وارد کنید تا به‌صورت آزمایشی به کیف پول اضافه شود.</p>
            </div>
          </header>

          <div class="topup__amounts">
            @for (preset of presets; track preset) {
              <button
                type="button"
                class="topup-chip"
                [class.topup-chip--active]="amount === preset"
                (click)="amount = preset"
              >
                {{ preset | toman }}
              </button>
            }
          </div>

          <div class="topup__form">
            <label class="topup__field">
              <span>مبلغ دلخواه (تومان)</span>
              <input
                type="number"
                class="input"
                name="amount"
                [(ngModel)]="amount"
                min="10000"
                max="50000000"
                step="10000"
                inputmode="numeric"
                placeholder="مثلاً ۲۰۰۰۰۰"
              />
            </label>
            <button
              type="button"
              class="btn btn--primary"
              [disabled]="toppingUp() || !amount || amount < 10000"
              (click)="topUp()"
            >
              <app-icon name="plus" [size]="17" />
              {{ toppingUp() ? 'در حال افزایش موجودی...' : 'افزایش موجودی' }}
            </button>
          </div>
          <small class="topup__hint">
            حداقل مبلغ افزایش موجودی ۱۰٬۰۰۰ تومان و حداکثر ۵۰٬۰۰۰٬۰۰۰ تومان است. در نسخهٔ نمایشی درگاه بانکی
            شبیه‌سازی می‌شود.
          </small>
        </section>

        <section class="card transactions">
          <header class="transactions__head">
            <h2>تراکنش‌های اخیر</h2>
            <span class="chip chip--neutral">
              {{ transactions().length | faNum }} تراکنش
            </span>
          </header>

          @if (transactions().length) {
            <ul class="tx-list">
              @for (tx of transactions(); track tx.id) {
                <li class="tx-item">
                  <span class="tx-item__icon" [class.tx-item__icon--in]="tx.amount > 0">
                    <app-icon [name]="tx.amount > 0 ? 'plus' : 'credit-card'" [size]="17" />
                  </span>
                  <div class="tx-item__text">
                    <strong>{{ tx.title }}</strong>
                    <small>
                      {{ tx.typeLabel }} · {{ tx.createdAt | jalaliDateTime }}
                    </small>
                  </div>
                  <div class="tx-item__amount">
                    <strong [class.tx-item__amount--in]="tx.amount > 0">
                      {{ tx.amount > 0 ? '+' : '−' }}{{ abs(tx.amount) | toman }}
                    </strong>
                    <small>مانده: {{ tx.balanceAfter | toman }}</small>
                  </div>
                </li>
              }
            </ul>
          } @else {
            <div class="empty-state">
              <span class="empty-state__icon"><app-icon name="credit-card" [size]="24" /></span>
              <h2>هنوز تراکنشی ثبت نشده است</h2>
              <p>پس از افزایش موجودی یا پرداخت هزینه‌ها، تراکنش‌ها در این بخش نمایش داده می‌شوند.</p>
            </div>
          }
        </section>
      }
    </div>
  `,
})
export class WalletComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly loading = signal(true);
  readonly toppingUp = signal(false);
  readonly balance = signal(0);
  readonly transactions = signal<Wallet['transactions']>([]);
  readonly presets = [100_000, 200_000, 500_000, 1_000_000];
  amount = 200_000;

  ngOnInit() {
    this.refresh();
  }

  private refresh() {
    this.api.wallet().subscribe({
      next: (wallet) => {
        this.apply(wallet);
        this.loading.set(false);
      },
      error: (error) => {
        this.loading.set(false);
        this.toast.error(error?.error?.message ?? 'دریافت اطلاعات کیف پول انجام نشد.');
      },
    });
  }

  private apply(wallet: Wallet) {
    this.balance.set(wallet.balance ?? 0);
    this.transactions.set(wallet.transactions ?? []);
  }

  topUp() {
    const value = Math.trunc(Number(this.amount) || 0);
    if (value < 10_000) {
      this.toast.error('حداقل مبلغ افزایش موجودی ۱۰٬۰۰۰ تومان است.');
      return;
    }
    if (value > 50_000_000) {
      this.toast.error('حداکثر مبلغ افزایش موجودی ۵۰٬۰۰۰٬۰۰۰ تومان است.');
      return;
    }
    if (this.toppingUp()) return;

    this.toppingUp.set(true);
    this.api.walletTopUp(value).subscribe({
      next: (wallet) => {
        this.toppingUp.set(false);
        this.apply(wallet);
        this.toast.success('موجودی کیف پول افزایش یافت.');
      },
      error: (error) => {
        this.toppingUp.set(false);
        this.toast.error(error?.error?.message ?? 'افزایش موجودی انجام نشد.');
      },
    });
  }

  abs(value: number): number {
    return Math.abs(value);
  }
}