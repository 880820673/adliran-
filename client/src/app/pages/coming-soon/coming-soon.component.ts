import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { IconComponent } from '../../shared/icon.component';

@Component({
  selector: 'app-coming-soon',
  imports: [RouterLink, IconComponent],
  templateUrl: './coming-soon.component.html',
  styleUrl: './coming-soon.component.scss',
})
export class ComingSoonComponent {
  private readonly route = inject(ActivatedRoute);

  readonly service = this.route.snapshot.queryParamMap.get('service')?.trim() ?? '';
  readonly group = this.route.snapshot.queryParamMap.get('group')?.trim() ?? '';
}
