import {
  Component,
  ElementRef,
  OnDestroy,
  effect,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { firstValueFrom } from 'rxjs';
import * as pdfjsLib from 'pdfjs-dist';
import type { PDFDocumentLoadingTask, PDFDocumentProxy } from 'pdfjs-dist';
import { ApiService } from '../core/api.service';
import { IconComponent } from './icon.component';

pdfjsLib.GlobalWorkerOptions.workerSrc = new URL(
  'pdfjs/pdf.worker.min.mjs',
  document.baseURI,
).toString();

/**
 * نمایش سند PDF ساخته‌شده در سرور.
 * رندر با PDF.js انجام می‌شود تا در موبایل و مرورگرهای بدون ویوئر داخلی هم درست دیده شود.
 */
@Component({
  selector: 'app-request-pdf',
  imports: [IconComponent],
  templateUrl: './request-pdf.component.html',
  styleUrl: './request-pdf.component.scss',
})
export class RequestPdfComponent implements OnDestroy {
  readonly requestId = input.required<string>();
  readonly fileName = input('document.pdf');

  private readonly api = inject(ApiService);
  private readonly pagesHost = viewChild.required<ElementRef<HTMLElement>>('pagesHost');

  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  readonly pageCount = signal(0);
  readonly zoom = signal(1);
  readonly blobUrl = signal<string | null>(null);

  private pdf: PDFDocumentProxy | null = null;
  private loadingTask: PDFDocumentLoadingTask | null = null;
  private renderToken = 0;
  private lastRenderKey = '';
  private resizeObserver: ResizeObserver | null = null;
  private resizeTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    effect(() => {
      const id = this.requestId();
      void this.load(id);
    });

    effect(() => {
      this.zoom();
      if (this.pdf) {
        void this.renderPages();
      }
    });
  }

  ngOnDestroy(): void {
    this.resizeObserver?.disconnect();
    if (this.resizeTimer) {
      clearTimeout(this.resizeTimer);
    }
    void this.disposePdf();
    const url = this.blobUrl();
    if (url) {
      URL.revokeObjectURL(url);
    }
  }

  zoomIn(): void {
    this.zoom.set(Math.min(3, Math.round((this.zoom() + 0.15) * 100) / 100));
  }

  zoomOut(): void {
    this.zoom.set(Math.max(0.5, Math.round((this.zoom() - 0.15) * 100) / 100));
  }

  zoomReset(): void {
    this.zoom.set(1);
  }

  zoomPercent(): number {
    return Math.round(this.zoom() * 100);
  }

  retry(): void {
    void this.load(this.requestId());
  }

  print(): void {
    window.print();
  }

  private async load(id: string): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    this.pageCount.set(0);
    this.lastRenderKey = '';
    await this.disposePdf();

    try {
      const blob = await firstValueFrom(this.api.requestDocumentPdf(id));
      const previous = this.blobUrl();
      if (previous) {
        URL.revokeObjectURL(previous);
      }
      this.blobUrl.set(URL.createObjectURL(blob));

      const data = new Uint8Array(await blob.arrayBuffer());
      const task = pdfjsLib.getDocument({ data });
      this.loadingTask = task;
      const doc = await task.promise;
      this.pdf = doc;
      this.pageCount.set(doc.numPages);
      this.loading.set(false);
      // یک تیک صبر می‌کنیم تا کلاس مخفی‌بودن از DOM برداشته شود و عرض واقعی قابل اندازه‌گیری باشد.
      await new Promise<void>((resolve) => setTimeout(resolve, 0));
      await this.renderPages();
      this.observeResize();
    } catch {
      this.loading.set(false);
      this.error.set('نمایش PDF سند ممکن نشد. لطفاً دوباره تلاش کنید.');
    }
  }

  private async renderPages(): Promise<void> {
    const doc = this.pdf;
    const host = this.pagesHost().nativeElement;
    if (!doc || !host) return;

    const available = Math.floor(host.clientWidth) - 2;
    // عرض نهایی: متناسب با ظرف، حداکثر ۹۰۰ پیکسل تا در دسکتاپ بیش از حد بزرگ نشود.
    const width = Math.max(240, Math.min(available > 0 ? available : 240, 900));
    const dpr = Math.min(window.devicePixelRatio || 1, 2.5);
    const zoom = this.zoom();

    // اگر عرض و بزرگ‌نمایی تغییر نکرده، دوباره رندر نکن؛ وگرنه با تغییر ارتفاع ظرف، حلقهٔ رندر ایجاد می‌شود.
    const key = `${width}|${zoom}`;
    if (key === this.lastRenderKey && host.childElementCount > 0) return;
    this.lastRenderKey = key;

    const token = ++this.renderToken;
    // ابتدا همهٔ صفحات در یک قطعهٔ جدا ساخته می‌شوند تا ظرف در میانهٔ کار خالی و دوباره پر نشود.
    const fragment = document.createDocumentFragment();

    for (let index = 1; index <= doc.numPages; index++) {
      if (token !== this.renderToken) return;

      const page = await doc.getPage(index);
      const base = page.getViewport({ scale: 1 });
      const scale = (width / base.width) * zoom;
      const viewport = page.getViewport({ scale: scale * dpr });

      const canvas = document.createElement('canvas');
      canvas.className = 'pdf-page';
      canvas.width = Math.max(1, Math.floor(viewport.width));
      canvas.height = Math.max(1, Math.floor(viewport.height));
      canvas.style.width = `${Math.floor(viewport.width / dpr)}px`;
      canvas.style.height = `${Math.floor(viewport.height / dpr)}px`;

      // «print» عمداً انتخاب شده تا رندر به requestAnimationFrame وابسته نباشد؛
      // در تب‌های پس‌زمینه و وب‌ویوهای موبایل، rAF متوقف می‌شود و رندر معلق می‌ماند.
      await page.render({ viewport, canvas, intent: 'print' }).promise;

      if (token !== this.renderToken) return;
      fragment.appendChild(canvas);
    }

    if (token !== this.renderToken) return;
    host.replaceChildren(fragment);
  }

  private observeResize(): void {
    if (this.resizeObserver || typeof ResizeObserver === 'undefined') return;
    this.resizeObserver = new ResizeObserver(() => {
      if (this.resizeTimer) {
        clearTimeout(this.resizeTimer);
      }
      this.resizeTimer = setTimeout(() => {
        if (this.pdf) {
          void this.renderPages();
        }
      }, 180);
    });
    this.resizeObserver.observe(this.pagesHost().nativeElement);
  }

  private async disposePdf(): Promise<void> {
    this.renderToken++;
    const task = this.loadingTask;
    this.loadingTask = null;
    this.pdf = null;
    if (task) {
      try {
        await task.destroy();
      } catch {
        // نادیده گرفتن خطای آزادسازی
      }
    }
  }
}
