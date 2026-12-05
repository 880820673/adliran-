import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SERVICE_GROUPS, SINGLE_SERVICES } from '../../core/services-menu';
import { IconComponent } from '../../shared/icon.component';
import { FaNumberPipe } from '../../shared/pipes';

@Component({
  selector: 'app-new-request',
  imports: [RouterLink, IconComponent, FaNumberPipe],
  templateUrl: './new-request.component.html',
  styleUrl: './new-request.component.scss',
})
export class NewRequestComponent {
  readonly sections = [
    ...SERVICE_GROUPS.map((group) => ({
      key: group.key,
      title: group.title,
      hint: group.hint,
      icon: group.icon,
      items: group.items,
    })),
    {
      key: 'documents',
      title: 'لوایح و اظهارنامه',
      hint: 'ارسال لایحه دفاعیه و ثبت اظهارنامه رسمی',
      icon: 'pen',
      items: SINGLE_SERVICES,
    },
  ];
}
