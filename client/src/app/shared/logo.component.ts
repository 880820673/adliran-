import { Component, input } from '@angular/core';

@Component({
  selector: 'app-logo',
  template: `
    <div class="brand" [class.brand--small]="small()">
      <svg class="brand__mark" viewBox="0 0 47 24" aria-hidden="true">
        <path d="M1 2h13v6H7v4h7v6H1V2z" fill="#1648F0" />
        <path d="M18 2h6.5v16H18V2z" fill="#1648F0" />
        <path d="M29 2h13v6h-7v4h7v6H29v-6h7v-4h-7V2z" fill="#1648F0" />
      </svg>
      <span class="brand__text">دادافزار</span>
    </div>
  `,
})
export class LogoComponent {
  readonly small = input(false);
}
