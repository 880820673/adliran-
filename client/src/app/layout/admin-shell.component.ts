import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { AdminBadges } from '../core/models';
import { IconComponent } from '../shared/icon.component';
import { LogoComponent } from '../shared/logo.component';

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

  readonly mobileMenu = signal(false);
  readonly userMenu = signal(false);
  readonly badges = signal<AdminBadges | null>(null);
  readonly initials = computed(() => (this.auth.user()?.firstName || 'م').charAt(0));

  ngOnInit() {
    this.auth.loadMe().subscribe({ error: () => undefined });
    this.loadBadges();
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() => this.loadBadges());
  }

  loadBadges() {
    this.api.adminBadges().subscribe({
      next: (value) => this.badges.set(value),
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
