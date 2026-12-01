import { Component, input } from '@angular/core';

@Component({
  selector: 'app-logo',
  template: `
    <img
      class="brand__mark"
      [src]="src()"
      [alt]="alt()"
      [class.brand__mark--small]="small()"
    />
  `,
})
export class LogoComponent {
  readonly src = input('/logo.png');
  readonly alt = input('دادافزار');
  readonly small = input(false);
}