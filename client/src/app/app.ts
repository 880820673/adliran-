import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { JOBS } from './core/reference-lookups';
import { ToastHostComponent } from './shared/toast-host.component';

@Component({
  imports: [RouterOutlet, ToastHostComponent],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  /** فهرست مشترک شغل‌ها؛ همهٔ فرم‌های اطلاعات اشخاص از datalist با شناسهٔ jobs-list استفاده می‌کنند. */
  readonly jobs = JOBS;
}
