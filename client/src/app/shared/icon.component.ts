import { Component, computed, input } from '@angular/core';

@Component({
  selector: 'app-icon',
  template: `<svg class="icon" [attr.width]="size()" [attr.height]="size()" aria-hidden="true"><use [attr.href]="href()"></use></svg>`,
})
export class IconComponent {
  readonly name = input.required<string>();
  readonly size = input(20);
  readonly href = computed(() => `/icons.svg#${this.name()}`);
}
