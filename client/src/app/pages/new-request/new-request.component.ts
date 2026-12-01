import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { REQUEST_KINDS } from '../../core/request-kinds';
import { IconComponent } from '../../shared/icon.component';

@Component({
  selector: 'app-new-request',
  imports: [RouterLink, IconComponent],
  templateUrl: './new-request.component.html',
  styleUrl: './new-request.component.scss',
})
export class NewRequestComponent {
  readonly kinds = REQUEST_KINDS;
}
