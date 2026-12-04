import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { Dashboard, RequestSummary } from '../../core/models';
import { REQUEST_KINDS, statusClass, wizardPath } from '../../core/request-kinds';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { JalaliPipe, TomanPipe } from '../../shared/pipes';

@Component({
  selector: 'app-dashboard',
  imports: [RouterLink, IconComponent, JalaliPipe, TomanPipe],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss',
})
export class DashboardComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);
  readonly auth = inject(AuthService);

  readonly dashboard = signal<Dashboard | null>(null);
  readonly loading = signal(true);
  readonly kinds = REQUEST_KINDS;
  readonly firstName = computed(() => {
    const name = this.auth.user()?.fullName?.trim();
    return name ? name.split(/\s+/)[0] : '';
  });
  readonly otherRequests = computed(() => {
    const data = this.dashboard();
    if (!data) return [];
    return data.requests.filter((item) => item.id !== data.activeRequest?.id).slice(0, 4);
  });

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    this.api.dashboard().subscribe({
      next: (data) => {
        this.dashboard.set(data);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت اطلاعات داشبورد با خطا مواجه شد.');
      },
    });
  }

  continueRequest(request: RequestSummary) {
    void this.router.navigateByUrl(wizardPath(request));
  }

  statusClass = statusClass;

  stepLabel(request: RequestSummary) {
    return `مرحله‌ی ${request.currentStep.toLocaleString('fa-IR')} از ۹`;
  }
}
