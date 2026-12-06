import { Component, ElementRef, forwardRef, inject, input, signal } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

/**
 * ادیتور ساده و سبک برای متن‌های چندخطی (مثل شرح درخواست).
 * قالب‌بندی پایه دارد و مقدار را به‌صورت HTML ذخیره می‌کند.
 */
@Component({
  selector: 'app-simple-editor',
  template: `
    <div class="editor" [class.editor--disabled]="isDisabled()">
      <div class="editor__toolbar" role="toolbar" aria-label="قالب‌بندی متن">
        <button type="button" class="editor__btn editor__btn--bold" title="درشت" (mousedown)="$event.preventDefault()" (click)="format('bold')">B</button>
        <button type="button" class="editor__btn editor__btn--italic" title="کج" (mousedown)="$event.preventDefault()" (click)="format('italic')">I</button>
        <button type="button" class="editor__btn editor__btn--underline" title="زیرخط" (mousedown)="$event.preventDefault()" (click)="format('underline')">U</button>
        <span class="editor__sep"></span>
        <button type="button" class="editor__btn" title="فهرست نقطه‌ای" (mousedown)="$event.preventDefault()" (click)="format('insertUnorderedList')">•</button>
        <button type="button" class="editor__btn" title="فهرست شماره‌دار" (mousedown)="$event.preventDefault()" (click)="format('insertOrderedList')">1.</button>
        <span class="editor__sep"></span>
        <button type="button" class="editor__btn" title="پاک‌کردن قالب‌بندی" (mousedown)="$event.preventDefault()" (click)="format('removeFormat')">✕</button>
      </div>

      <div
        #surface
        class="editor__surface"
        contenteditable="true"
        role="textbox"
        aria-multiline="true"
        [attr.data-placeholder]="placeholder()"
        [attr.contenteditable]="isDisabled() ? 'false' : 'true'"
        (input)="onInput()"
        (blur)="onBlur()"
        (paste)="onPaste($event)"
      ></div>
    </div>
  `,
  styles: [
    `
      .editor {
        border: 1px solid var(--line);
        border-radius: 12px;
        background: var(--surface-2);
        overflow: hidden;
        transition:
          border-color 0.16s var(--ease),
          box-shadow 0.16s var(--ease);
      }

      .editor:focus-within {
        border-color: var(--primary);
        box-shadow: 0 0 0 3px color-mix(in srgb, var(--primary) 12%, transparent);
      }

      .editor--disabled {
        opacity: 0.65;
        pointer-events: none;
      }

      .editor__toolbar {
        display: flex;
        align-items: center;
        gap: 4px;
        padding: 6px 8px;
        border-bottom: 1px solid var(--line-soft);
        background: var(--surface);
        flex-wrap: wrap;
      }

      .editor__btn {
        min-width: 30px;
        height: 30px;
        padding: 0 7px;
        border: 1px solid transparent;
        border-radius: 8px;
        background: transparent;
        color: var(--ink-soft);
        font-size: 13px;
        line-height: 1;
        cursor: pointer;
        display: inline-flex;
        align-items: center;
        justify-content: center;
        transition:
          background 0.14s var(--ease),
          color 0.14s var(--ease),
          border-color 0.14s var(--ease);
      }

      .editor__btn:hover {
        background: var(--surface-2);
        color: var(--ink);
        border-color: var(--line-soft);
      }

      .editor__btn--bold {
        font-weight: 800;
      }

      .editor__btn--italic {
        font-style: italic;
        font-family: serif;
      }

      .editor__btn--underline {
        text-decoration: underline;
      }

      .editor__sep {
        width: 1px;
        height: 18px;
        background: var(--line-soft);
        margin: 0 3px;
      }

      .editor__surface {
        min-height: 220px;
        max-height: 460px;
        overflow-y: auto;
        padding: 12px 14px;
        font-size: 13.5px;
        line-height: 2;
        color: var(--ink);
        outline: none;
        text-align: right;
        direction: rtl;
        word-break: break-word;
      }

      .editor__surface:empty::before {
        content: attr(data-placeholder);
        color: var(--muted-2);
        pointer-events: none;
      }

      .editor__surface :is(ul, ol) {
        margin: 6px 0;
        padding-inline-start: 22px;
      }

      .editor__surface :is(p) {
        margin: 0 0 8px;
      }
    `,
  ],
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => SimpleEditorComponent),
      multi: true,
    },
  ],
})
export class SimpleEditorComponent implements ControlValueAccessor {
  readonly placeholder = input('متن را اینجا بنویسید...');

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly disabled = signal(false);
  private onChange: (value: string) => void = () => {};
  private onTouched: () => void = () => {};

  isDisabled() {
    return this.disabled();
  }

  writeValue(value: string | null): void {
    const el = this.surface();
    const next = value ?? '';
    if (el && el.innerHTML !== next) {
      el.innerHTML = next;
    }
  }

  registerOnChange(fn: (value: string) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
  }

  format(command: string): void {
    if (this.disabled()) return;
    const el = this.surface();
    if (!el) return;
    el.focus();
    try {
      document.execCommand('styleWithCSS', false, 'false');
    } catch {
      // برخی مرورگرها از این دستور پشتیبانی نمی‌کنند؛ ادامه می‌دهیم.
    }
    document.execCommand(command, false);
    this.sync();
  }

  onInput(): void {
    this.sync();
  }

  onBlur(): void {
    this.onTouched();
  }

  onPaste(event: ClipboardEvent): void {
    event.preventDefault();
    const text = event.clipboardData?.getData('text/plain') ?? '';
    document.execCommand('insertText', false, text);
    this.sync();
  }

  private sync(): void {
    const html = this.surface()?.innerHTML ?? '';
    this.onChange(html);
  }

  private surface(): HTMLDivElement | null {
    return this.host.nativeElement.querySelector<HTMLDivElement>('.editor__surface');
  }
}
