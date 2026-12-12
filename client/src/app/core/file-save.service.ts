import { Injectable, inject } from '@angular/core';
import { ToastService } from './toast.service';

const MIME_BY_EXTENSION: Record<string, string> = {
  pdf: 'application/pdf',
  jpg: 'image/jpeg',
  jpeg: 'image/jpeg',
  png: 'image/png',
  webp: 'image/webp',
  gif: 'image/gif',
};

/** ذخیرهٔ فایل با پرسیدن مسیر از کاربر (پنجرهٔ «ذخیره در کجا») و بازگشت به دانلود معمول. */
@Injectable({ providedIn: 'root' })
export class FileSaveService {
  private readonly toast = inject(ToastService);

  async save(url: string, fileName: string) {
    const picker = (window as any).showSaveFilePicker;
    const canPick = typeof picker === 'function' && window.isSecureContext;
    if (canPick) {
      try {
        const handle = await picker.call(window, this.options(fileName));
        const blob = await this.fetchBlob(url);
        const writable = await handle.createWritable();
        await writable.write(blob);
        await writable.close();
        this.toast.success('فایل ذخیره شد.');
        return;
      } catch (error: any) {
        // کاربر پنجرهٔ ذخیره را بست.
        if (error?.name === 'AbortError') return;
      }
    }

    try {
      const blob = await this.fetchBlob(url);
      const objectUrl = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = objectUrl;
      link.download = fileName;
      document.body.appendChild(link);
      link.click();
      link.remove();
      setTimeout(() => URL.revokeObjectURL(objectUrl), 10000);
      if (!canPick) {
        this.toast.info(
          'این مرورگر پنجرهٔ انتخاب مسیر را در دسترس ندارد؛ فایل در پوشهٔ دانلود ذخیره شد.',
        );
      }
    } catch {
      window.open(url, '_blank', 'noopener');
    }
  }

  /** نام فایل را از انتهای آدرس استخراج می‌کند. */
  fileNameFromUrl(url?: string | null, fallback = 'file') {
    if (!url) return fallback;
    const path = url.split('?')[0].split('#')[0];
    const name = decodeURIComponent(path.substring(path.lastIndexOf('/') + 1));
    return name || fallback;
  }

  private async fetchBlob(url: string) {
    const response = await fetch(url);
    if (!response.ok) throw new Error('download failed');
    return response.blob();
  }

  private options(fileName: string) {
    const extension = (fileName.split('.').pop() ?? '').toLowerCase();
    const mime = MIME_BY_EXTENSION[extension];
    const options: any = { suggestedName: fileName };
    if (mime) {
      options.types = [{ description: 'فایل', accept: { [mime]: [`.${extension}`] } }];
    }
    return options;
  }
}
