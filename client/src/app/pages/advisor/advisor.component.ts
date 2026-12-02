import { Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IconComponent } from '../../shared/icon.component';

interface ChatMessage {
  from: 'user' | 'bot';
  text: string;
}

@Component({
  selector: 'app-advisor',
  imports: [FormsModule, IconComponent],
  styleUrl: './advisor.component.scss',
  template: `
    <div class="advisor-page content">
      <header class="page-head">
        <div>
          <h1>مشاور حقوقی هوشمند</h1>
          <p>بر اساس قوانین و آرای قضایی راهنمایی اولیه دریافت کنید.</p>
        </div>
        <span class="chip chip--info"><app-icon name="sparkles" [size]="14" /> دستیار هوشمند عدل‌ایران</span>
      </header>

      <div class="chat card">
        <div class="chat__head">
          <span class="chat__avatar"><app-icon name="sparkles" [size]="20" /></span>
          <div>
            <strong>دستیار حقوقی</strong>
            <small>پاسخ‌ها جنبه راهنمایی دارد و جایگزین مشاوره وکیل نیست.</small>
          </div>
        </div>

        <div class="chat__body">
          @for (message of messages(); track $index) {
            <div class="bubble" [class.bubble--user]="message.from === 'user'">
              {{ message.text }}
            </div>
          }
        </div>

        <form class="chat__input" (ngSubmit)="send()">
          <input
            name="message"
            [(ngModel)]="draft"
            placeholder="ماجرای خود را بنویسید؛ مثلاً درباره مطالبه وجه چک..."
            autocomplete="off"
          />
          <button type="submit" class="btn btn--primary btn--sm" [disabled]="!draft.trim()">
            <app-icon name="send" [size]="16" />
            ارسال
          </button>
        </form>
      </div>
    </div>
  `,
})
export class AdvisorComponent {
  readonly messages = signal<ChatMessage[]>([
    {
      from: 'bot',
      text: 'سلام 👋 من دستیار حقوقی عدل‌ایران هستم. موضوع حقوقی خود را بنویسید تا بر اساس اطلاعات اولیه، مسیر مناسب (اظهارنامه، دادخواست، شکواییه یا لایحه) را پیشنهاد کنم.',
    },
  ]);
  draft = '';

  send() {
    const text = this.draft.trim();
    if (!text) return;
    this.messages.update((items) => [...items, { from: 'user', text }]);
    this.draft = '';
    setTimeout(() => {
      this.messages.update((items) => [
        ...items,
        {
          from: 'bot',
          text: 'برای ارائه راهنمایی دقیق‌تر، مستندات و تاریخ وقوع موضوع را آماده کنید. اگر مطالبه مالی دارید، ابتدا ارسال اظهارنامه پیشنهاد می‌شود؛ در صورت عدم پاسخ، طرح دادخواست در مرجع صالح گام بعدی است. این نسخه نمایشی است و پاسخ نهایی توسط وکیل بررسی می‌شود.',
        },
      ]);
    }, 700);
  }
}
