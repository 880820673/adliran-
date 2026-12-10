import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { catchError, filter, forkJoin, of } from 'rxjs';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { AdminBadges } from '../core/models';
import { IconComponent } from '../shared/icon.component';
import { LogoComponent } from '../shared/logo.component';
import { ThemeService } from '../core/theme.service';

export interface AdminStage {
  label: string;
  icon: string;
  status: string;
}

@Component({
  selector: 'app-admin-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, IconComponent, LogoComponent],
  templateUrl: './admin-shell.component.html',
  styleUrl: './admin-shell.component.scss',
})
export class AdminShellComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly theme = inject(ThemeService);
  readonly mobileMenu = signal(false);
  readonly userMenu = signal(false);
  readonly badges = signal<AdminBadges | null>(null);
  readonly initials = computed(() => (this.auth.user()?.firstName || 'U.').charAt(0));

  readonly stages: AdminStage[] = [
    { label: 'در انتظار بررسی دفتر', icon: 'hourglass', status: 'AwaitingOffice' },
    { label: 'در انتظار هزینهٔ دادرسی', icon: 'credit-card', status: 'AwaitingCourtFee' },
    { label: 'در انتظار امضا', icon: 'file-signature', status: 'AwaitingSignature' },
    { label: 'نیازمند ویرایش', icon: 'alert-triangle', status: 'NeedsRevision' },
    { label: 'تکمیل‌شده', icon: 'check-circle', status: 'Completed' },
  ];

  readonly stageCounts = signal<Record<string, number>>({});
  readonly onRequests = signal(false);
  readonly activeStatus = signal('');

  ngOnInit() {
    this.auth.loadMe().subscribe({ error: () => undefined });
    this.syncRoute();
    this.loadBadges();
    this.loadStageCounts();
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() => {
        this.syncRoute();
        this.loadBadges();
        this.loadStageCounts();
      });
  }

  private syncRoute() {
    const [path, search] = this.router.url.split('?');
    const onRequests = path.startsWith('/admin/requests');
    this.onRequests.set(onRequests);
    this.activeStatus.set(onRequests ? (new URLSearchParams(search ?? '').get('status') ?? '') : '');
  }

  loadBadges() {
    this.api.adminBadges().subscribe({
      next: (value) => this.badges.set(value),
      error: () => undefined,
    });
  }

  loadStageCounts() {
    forkJoin(
      this.stages.map((stage) =>
        this.api.adminRequests({ status: stage.status, page: 1, pageSize: 1 }).pipe(catchError(() => of(null))),
      ),
    ).subscribe({
      next: (results) => {
        const counts: Record<string, number> = {};
        results.forEach((result, index) => {
          if (result) counts[this.stages[index].status] = result.total;
        });
        this.stageCounts.set(counts);
      },
      error: () => undefined,
    });
  }

  toggleMenu() {
    this.userMenu.update((value) => !value);
  }

  closeMenus() {
    this.mobileMenu.set(false);
    this.userMenu.set(false);
  }

  logout() {
    this.auth.logout();
  }

  refresh() {
    window.location.reload();
  }
}
