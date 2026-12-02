import { Component, input } from '@angular/core';

@Component({
  selector: 'app-logo',
  template: `
    <span class="brand" [class.brand--light]="light()" [class.brand--sm]="small()">
      <span class="brand__emblem" aria-hidden="true">
        <svg viewBox="0 0 32 32">
          <path d="M16 7.5v17" />
          <path d="M10.5 24.5h11" />
          <path d="M7 10.5h18" />
          <path d="M7 10.5 4.2 17a3 3 0 0 0 5.6 0L7 10.5Z" />
          <path d="M25 10.5 22.2 17a3 3 0 0 0 5.6 0L25 10.5Z" />
          <circle cx="16" cy="5.8" r="1.5" />
        </svg>
      </span>
      <span class="brand__text">
        <strong>عدل‌ایران</strong>
        <small>سامانه خدمات قضایی</small>
      </span>
    </span>
  `,
})
export class LogoComponent {
  readonly light = input(false);
  readonly small = input(false);
}
