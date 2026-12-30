import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { ToastService } from '../../core/toast.service';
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
        <span class="chip chip--info"><app-icon name="sparkles" [size]="14" /> دستیار هوشمند عدل برتر</span>
      </header>

      <div class="chat card">
        <div class="chat__head">
          <span class="chat__avatar"><app-icon name="sparkles" [size]="20" /></span>
          <div>
            <strong>دستیار حقوقی</strong>
            <small>پاسخ‌ها جنبه راهنمایی دارد و جایگزین مشاوره وکیل نیست.</small>
          </div>
        </div>

        <div class="chat__body" #body>
          @for (message of messages(); track $index) {
            <div class="bubble" [class.bubble--user]="message.from === 'user'">
              {{ message.text }}
            </div>
          }
          @if (sending()) {
            <div class="bubble bubble--typing">در حال نوشتن پاسخ…</div>
          }
        </div>

        <form class="chat__input" (ngSubmit)="send()">
          <input
            name="message"
            [(ngModel)]="draft"
            placeholder="ماجرای خود را بنویسید؛ مثلاً درباره مطالبه وجه چک..."
            autocomplete="off"
            [disabled]="sending()"
          />
          <button type="submit" class="btn btn--primary btn--sm" [disabled]="sending() || !draft.trim()">
            <app-icon name="send" [size]="16" />
            ارسال
          </button>
        </form>
      </div>
    </div>
  `,
})
export class AdvisorComponent {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly messages = signal<ChatMessage[]>([
    {
      from: 'bot',
      text: 'سلام 👋 من دستیار حقوقی عدل برتر هستم. موضوع حقوقی خود را بنویسید تا بر اساس اطلاعات اولیه، مسیر مناسب (اظهارنامه، دادخواست، شکوائیه یا لایحه) را پیشنهاد کنم.',
    },
  ]);
  readonly sending = signal(false);
  draft = '';

  send() {
    const text = this.draft.trim();
    if (!text || this.sending()) return;

    this.messages.update((items) => [...items, { from: 'user', text }]);
    this.draft = '';
    this.sending.set(true);

    const history = this.messages().map((message) => ({
      role: message.from === 'user' ? ('user' as const) : ('assistant' as const),
      content: message.text,
    }));

    this.api.advisorChat(history).subscribe({
      next: (res) => {
        this.sending.set(false);
        this.messages.update((items) => [...items, { from: 'bot', text: res.reply }]);
      },
      error: (error) => {
        this.sending.set(false);
        this.toast.error(error?.error?.message ?? 'ارسال سؤال انجام نشد. دوباره تلاش کنید.');
      },
    });
  }
}
