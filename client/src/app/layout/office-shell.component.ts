import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { OfficeSummary, OfficeTicketSummary } from '../core/models';
import { ThemeService } from '../core/theme.service';
import { ToastService } from '../core/toast.service';
import { IconComponent } from '../shared/icon.component';
import { LogoComponent } from '../shared/logo.component';
import { JalaliDateTimePipe } from '../shared/pipes';

@Component({
  selector: 'app-office-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, IconComponent, LogoComponent, JalaliDateTimePipe],
  templateUrl: './office-shell.component.html',
  styleUrl: './office-shell.component.scss',
})
export class OfficeShellComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly toast = inject(ToastService);
  readonly theme = inject(ThemeService);

  readonly mobileMenu = signal(false);
  readonly userMenu = signal(false);
  readonly bellOpen = signal(false);
  readonly summary = signal<OfficeSummary | null>(null);
  readonly tickets = signal<OfficeTicketSummary[]>([]);
  readonly newTickets = computed(() => this.tickets().filter((ticket) => ticket.hasNewCitizenMessage));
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

    const timer = setInterval(() => {
      if (document.visibilityState === 'visible') this.loadSummary();
    }, 30000);
    this.destroyRef.onDestroy(() => clearInterval(timer));
  }

  loadSummary() {
    this.api.officeSummary().subscribe({
      next: (value) => this.applySummary(value),
      error: () => undefined,
    });
    this.api.officeTickets().subscribe({
      next: (items) => this.tickets.set(items),
      error: () => undefined,
    });
  }

  toggleBell() {
    this.bellOpen.update((value) => !value);
    this.userMenu.set(false);
  }

  goToInbox() {
    this.closeMenus();
    void this.router.navigate(['/office/messages']);
  }

  private lastNewTickets: number | null = null;

  private applySummary(value: OfficeSummary) {
    const previous = this.lastNewTickets;
    const current = value.newTickets ?? 0;
    this.lastNewTickets = current;
    this.summary.set(value);

    if (previous !== null && current > previous) {
      const diff = current - previous;
      this.toast.info(`🔔 ${diff.toLocaleString('fa-IR')} تیکت جدید از شهروند دارید.`);
    }
  }

  toggleMenu() {
    this.userMenu.update((value) => !value);
  }

  closeMenus() {
    this.mobileMenu.set(false);
    this.userMenu.set(false);
    this.bellOpen.set(false);
  }

  logout() {
    this.auth.logout();
  }

  refresh() {
    window.location.reload();
  }
}
