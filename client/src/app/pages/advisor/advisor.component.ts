import { Component, ElementRef, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import {
  AdvisorAnalysisResult,
  AdvisorMessage,
  AdvisorSession,
  AdvisorSessionSummary,
  AdvisorTokenUsage,
  Attachment,
  PaymentMethod,
} from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { FaNumberPipe, JalaliDateTimePipe, TomanPipe } from '../../shared/pipes';
import { RequestPdfComponent } from '../../shared/request-pdf.component';

interface FlowStep {
  n: number;
  title: string;
  icon: string;
}

@Component({
  selector: 'app-advisor',
  imports: [FormsModule, RouterLink, IconComponent, FaNumberPipe, TomanPipe, JalaliDateTimePipe, RequestPdfComponent],
  templateUrl: './advisor.component.html',
  styleUrl: './advisor.component.scss',
})
export class AdvisorComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  private readonly chatBody = viewChild<ElementRef<HTMLDivElement>>('chatBody');
  private readonly chatInput = viewChild<ElementRef<HTMLTextAreaElement>>('chatInput');

  readonly loading = signal(true);
  readonly feeAmount = signal(140000);
  readonly activeSession = signal<AdvisorSession | null>(null);
  readonly resultTab = signal<'summary' | 'text' | 'preview' | 'docs'>('summary');
  readonly lastResult = signal<AdvisorAnalysisResult | null>(null);
  readonly lastChatUsage = signal<AdvisorTokenUsage | null>(null);
  readonly draftContent = signal('');
  readonly draftLoading = signal(false);
  private draftRequestId: string | null = null;
  readonly history = signal<AdvisorSessionSummary[]>([]);
  readonly walletBalance = signal(0);
  readonly paymentMethod = signal<PaymentMethod>('Direct');
  readonly walletEnough = computed(() => this.walletBalance() >= this.feeAmount());
  readonly pastSessions = computed(() => {
    const activeId = this.activeSession()?.id;
    return this.history().filter((item) => item.id !== activeId);
  });
  readonly paying = signal(false);
  readonly reopening = signal(false);
  readonly uploading = signal(false);
  readonly sending = signal(false);
  readonly attachments = signal<Attachment[]>([]);
  readonly messages = signal<AdvisorMessage[]>([]);
  draft = '';

  readonly greeting =
    'سلام 👋 من مشاور هوشمند عدل برتر هستم. ماجرای خود را خیلی ساده و با زبان خودتان تعریف کنید تا با چند سؤال کوتاه اطلاعات لازم را جمع کنم و پیش‌نویس سند حقوقی شما (دادخواست، اظهارنامه، شکوائیه یا لایحه) را آماده کنم. هر عکس یا فایلی هم که دارید می‌توانید بارگذاری کنید.';

  readonly quickExamples: string[] = [
    'یک نفر چک ۲۰ میلیون تومانی به من داده و پول را پس نمی‌دهد.',
    'می‌خواهم از کسی که پولم را گرفته شکایت کنم.',
    'برای پرونده‌ای که در دادگاه دارم لایحه می‌خواهم.',
    'می‌خواهم به طرف قراردادم اظهارنامه رسمی بفرستم.',
  ];

  readonly flowSteps: FlowStep[] = [
    { n: 1, title: 'پرداخت هزینه', icon: 'credit-card' },
    { n: 2, title: 'گفتگو با مشاور', icon: 'message' },
    { n: 3, title: 'سند آماده', icon: 'sparkles' },
  ];

  ngOnInit() {
    this.api.advisorState().subscribe({
      next: (state) => {
        this.feeAmount.set(state.feeAmount || 140000);
        this.lastResult.set(null);
        this.draftContent.set('');
        this.draftRequestId = null;
        this.history.set(state.history ?? []);
        this.walletBalance.set(state.walletBalance ?? 0);
        this.paymentMethod.set(this.walletEnough() ? 'Wallet' : 'Direct');
        const session = state.activeSession ?? null;
        if (session) this.hydrateSession(session);
        this.loading.set(false);
      },
      error: (error) => {
        this.loading.set(false);
        this.toast.error(error?.error?.message ?? 'دریافت وضعیت مشاور هوشمند انجام نشد.');
      },
    });
  }

  selectResultTab(tab: 'summary' | 'text' | 'preview' | 'docs') {
    this.resultTab.set(tab);
  }

  scrollToPreview() {
    this.resultTab.set('preview');
    setTimeout(
      () => document.getElementById('advisor-preview')?.scrollIntoView({ behavior: 'smooth', block: 'start' }),
      50,
    );
  }

  pickPaymentMethod(method: PaymentMethod) {
    if (method === 'Wallet' && !this.walletEnough()) {
      this.toast.info('موجودی کیف پول کافی نیست؛ ابتدا از بخش کیف پول آن را افزایش دهید.');
      return;
    }
    this.paymentMethod.set(method);
  }

  startNew() {
    this.lastResult.set(null);
    this.lastChatUsage.set(null);
    this.draftContent.set('');
    this.draftRequestId = null;
    this.paymentMethod.set(this.walletEnough() ? 'Wallet' : 'Direct');
    setTimeout(() => window.scrollTo({ top: 0, behavior: 'smooth' }), 0);
  }

  private loadDraftContent(requestId: string) {
    this.draftRequestId = requestId;
    this.draftContent.set('');
    this.draftLoading.set(true);
    this.api.request(requestId).subscribe({
      next: (detail) => {
        if (this.draftRequestId !== requestId) return;
        this.draftContent.set(detail.content ?? '');
        this.draftLoading.set(false);
      },
      error: () => {
        if (this.draftRequestId !== requestId) return;
        this.draftLoading.set(false);
      },
    });
  }

  backToChat(sessionId: string) {
    if (this.reopening() || this.sending()) return;
    this.reopening.set(true);
    this.api.advisorReopen(sessionId).subscribe({
      next: (session) => {
        this.reopening.set(false);
        this.lastResult.set(null);
        this.lastChatUsage.set(null);
        this.draftContent.set('');
        this.draftRequestId = null;
        this.draft = '';
        this.hydrateSession(session);
        this.refreshHistory();
        this.toast.success('گفتگو باز شد؛ اگر موردی یادتان آمده بنویسید تا پیش‌نویس به‌روز شود.');
        setTimeout(() => this.chatInput()?.nativeElement.focus(), 50);
      },
      error: (error) => {
        this.reopening.set(false);
        this.toast.error(error?.error?.message ?? 'بازکردن گفتگو انجام نشد. دوباره تلاش کنید.');
      },
    });
  }

  private refreshWallet() {
    this.api.wallet().subscribe({
      next: (wallet) => {
        this.walletBalance.set(wallet.balance ?? 0);
        if (!this.walletEnough() && this.paymentMethod() === 'Wallet') {
          this.paymentMethod.set('Direct');
        }
      },
      error: () => undefined,
    });
  }

  private refreshHistory() {
    this.api.advisorState().subscribe({
      next: (state) => {
        this.history.set(state.history ?? []);
        this.walletBalance.set(state.walletBalance ?? this.walletBalance());
      },
      error: () => undefined,
    });
  }

  private hydrateSession(session: AdvisorSession) {
    this.activeSession.set(session);
    this.attachments.set(session.attachments ?? []);

    const history: AdvisorMessage[] = (session.messages ?? [])
      .filter((item) => !!item.content?.trim())
      .map((item) => ({
        role: item.role === 'assistant' ? ('assistant' as const) : ('user' as const),
        content: item.content,
      }));

    if (!history.length && session.description?.trim()) {
      history.push({ role: 'user', content: session.description.trim() });
    }

    this.messages.set(history);
    this.scrollChat();
  }

  stepNo(): number {
    if (this.activeSession()) return 2;
    if (this.lastResult()) return 3;
    return 1;
  }

  pay() {
    if (this.paying()) return;
    if (this.paymentMethod() === 'Wallet' && !this.walletEnough()) {
      this.toast.error('موجودی کیف پول کافی نیست؛ ابتدا از بخش کیف پول آن را افزایش دهید یا پرداخت مستقیم را انتخاب کنید.');
      return;
    }
    this.paying.set(true);
    this.api.advisorPay(this.paymentMethod()).subscribe({
      next: (session) => {
        this.paying.set(false);
        this.lastResult.set(null);
        this.lastChatUsage.set(null);
        this.draftContent.set('');
        this.draftRequestId = null;
        this.draft = '';
        this.hydrateSession(session);
        this.refreshWallet();
        this.refreshHistory();
        this.toast.success(
          this.paymentMethod() === 'Wallet'
            ? 'هزینهٔ مشاوره از کیف پول پرداخت شد. ماجرای خود را برای مشاور بنویسید.'
            : 'هزینهٔ مشاوره پرداخت شد. ماجرای خود را برای مشاور بنویسید.',
        );
        setTimeout(() => this.chatInput()?.nativeElement.focus(), 50);
      },
      error: (error) => {
        this.paying.set(false);
        this.toast.error(error?.error?.message ?? 'ثبت پرداخت انجام نشد. دوباره تلاش کنید.');
      },
    });
  }

  onKeydown(event: Event) {
    const keyboard = event as KeyboardEvent;
    if (keyboard.key === 'Enter' && !keyboard.shiftKey) {
      keyboard.preventDefault();
      this.send();
    }
  }

  useExample(text: string) {
    if (this.sending()) return;
    this.draft = text;
    setTimeout(() => this.chatInput()?.nativeElement.focus(), 0);
  }

  send() {
    const text = this.draft.trim();
    if (!text || !this.activeSession() || this.sending() || this.uploading()) return;

    this.draft = '';
    this.messages.update((items) => [...items, { role: 'user', content: text }]);
    this.sendChat({ message: text }, text);
  }

  finishNow() {
    const session = this.activeSession();
    if (!session || this.sending() || this.uploading()) return;

    const text = this.draft.trim();
    if (!text && !this.hasAnything()) return;

    if (text) {
      this.draft = '';
      this.messages.update((items) => [...items, { role: 'user', content: text }]);
    }

    this.sendChat({ message: text || null, forceAnalyze: true }, text || null);
  }

  hasAnything(): boolean {
    return (
      !!this.draft.trim() ||
      this.attachments().length > 0 ||
      this.messages().some((item) => item.role === 'user')
    );
  }

  private sendChat(payload: { message?: string | null; forceAnalyze?: boolean }, optimisticText: string | null) {
    const session = this.activeSession();
    if (!session) return;

    this.sending.set(true);
    this.scrollChat();

    this.api
      .advisorSessionChat(session.id, {
        ...payload,
        attachmentIds: this.attachments().map((file) => file.id),
      })
      .subscribe({
        next: (res) => {
          this.sending.set(false);
          if (res.attachments) {
            this.attachments.set(res.attachments);
          }
          if (res.tokenUsage) {
            this.lastChatUsage.set(res.tokenUsage);
          }
          if (res.reply) {
            this.messages.update((items) => [...items, { role: 'assistant', content: res.reply }]);
          }
          if (res.result) {
            this.completeAnalysis(res.result);
          } else {
            this.scrollChat();
          }
        },
        error: (error) => {
          this.sending.set(false);
          if (optimisticText !== null) {
            this.messages.update((items) => items.slice(0, -1));
            if (!this.draft.trim()) this.draft = optimisticText;
          }
          this.toast.error(error?.error?.message ?? 'ارتباط با مشاور برقرار نشد. دوباره تلاش کنید.');
        },
      });
  }

  private completeAnalysis(result: AdvisorAnalysisResult) {
    this.resultTab.set('summary');
    this.lastResult.set(result);
    this.lastChatUsage.set(null);
    this.loadDraftContent(result.requestId);
    this.activeSession.set(null);
    this.messages.set([]);
    this.attachments.set([]);
    this.draft = '';
    this.refreshHistory();
    this.toast.success('تحلیل انجام شد و پیش‌نویس سند به‌صورت خودکار ساخته شد.');
    setTimeout(() => window.scrollTo({ top: 0, behavior: 'smooth' }), 0);
  }

  onFilesSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const selected = Array.from(input.files ?? []);
    input.value = '';
    if (!selected.length || this.uploading() || this.sending()) return;

    const valid = selected.filter((file) => {
      if (file.size > 5 * 1024 * 1024) {
        this.toast.error(`حجم فایل «${file.name}» بیشتر از ۵ مگابایت است.`);
        return false;
      }
      if (!/\.(jpg|jpeg|png|pdf)$/i.test(file.name)) {
        this.toast.error(`فرمت فایل «${file.name}» مجاز نیست؛ فقط JPG، PNG یا PDF.`);
        return false;
      }
      return true;
    });

    if (!valid.length) return;

    this.uploading.set(true);
    let remaining = valid.length;
    const done = () => {
      remaining -= 1;
      if (remaining <= 0) this.uploading.set(false);
    };

    for (const file of valid) {
      this.api.upload(file).subscribe({
        next: (attachment) => {
          this.attachments.update((items) => [...items.filter((item) => item.id !== attachment.id), attachment]);
          this.persistAttachments();
          this.scrollChat();
          done();
        },
        error: (error) => {
          this.toast.error(error?.error?.message ?? `بارگذاری فایل «${file.name}» انجام نشد.`);
          done();
        },
      });
    }
  }

  removeAttachment(id: string) {
    if (this.sending()) return;
    this.attachments.update((items) => items.filter((item) => item.id !== id));
    this.persistAttachments();
  }

  private persistAttachments() {
    const session = this.activeSession();
    if (!session) return;
    this.api
      .advisorSaveDraft(session.id, {
        description: null,
        attachmentIds: this.attachments().map((file) => file.id),
      })
      .subscribe({ error: () => undefined });
  }

  private scrollChat() {
    setTimeout(() => {
      const el = this.chatBody()?.nativeElement;
      if (el) el.scrollTop = el.scrollHeight;
    }, 20);
  }

  isImage(file: Attachment): boolean {
    return (
      (file.contentType ?? '').startsWith('image/') ||
      /\.(jpe?g|png|webp|gif)$/i.test(file.fileName ?? '')
    );
  }

  fileUrl(url?: string | null): string {
    return this.api.fileUrl(url);
  }

  fileSize(bytes: number): string {
    if (!Number.isFinite(bytes)) return '';
    if (bytes < 1024) return `${bytes.toLocaleString('fa-IR')} بایت`;
    if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024).toLocaleString('fa-IR')} کیلوبایت`;
    return `${(bytes / (1024 * 1024)).toLocaleString('fa-IR', { maximumFractionDigits: 1 })} مگابایت`;
  }
}