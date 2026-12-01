import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { OfficeSummary } from '../core/models';
import { IconComponent } from '../shared/icon.component';
import { LogoComponent } from '../shared/logo.component';

@Component({
  selector: 'app-office-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, IconComponent, LogoComponent],
  templateUrl: './office-shell.component.html',
  styleUrl: './office-shell.component.scss',
})
export class OfficeShellComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly mobileMenu = signal(false);
  readonly userMenu = signal(false);
  readonly summary = signal<OfficeSummary | null>(null);
  readonly initials = computed(() => (this.auth.user()?.firstName || 'د').charAt(0));
  readonly officeCodeFa = computed(() => this.toFa(this.summary()?.officeCode ?? '4448'));

  toFa(value: string): string {
    return value.replace(/\d/g, (digit) => '۰۱۲۳۴۵۶۷۸۹'[Number(digit)]);
  }

  readonly qrCells = computed(() => {
    const cells: boolean[] = [];
    for (let y = 0; y < 21; y++) {
      for (let x = 0; x < 21; x++) {
        const finder = (x < 7 && y < 7) || (x > 13 && y < 7) || (x < 7 && y > 13);
        if (finder) {
          const lx = x > 13 ? x - 14 : x;
          const ly = y > 13 ? y - 14 : y;
          const border = lx === 0 || lx === 6 || ly === 0 || ly === 6;
          const core = lx >= 2 && lx <= 4 && ly >= 2 && ly <= 4;
          cells.push(border || core);
        } else {
          cells.push((x * 7 + y * 13 + x * y) % 7 < 3);
        }
      }
    }
    return cells;
  });

  ngOnInit() {
    this.loadSummary();
    this.auth.loadMe().subscribe({ error: () => undefined });
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() => this.loadSummary());
  }

  loadSummary() {
    this.api.officeSummary().subscribe({
      next: (value) => this.summary.set(value),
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
