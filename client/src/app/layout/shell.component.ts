import {
  Component,
  HostListener,
  OnDestroy,
  OnInit,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { CitizenTicketAlert } from '../core/models';
import { SERVICE_GROUPS, SINGLE_SERVICES, ServiceGroup } from '../core/services-menu';
import { ThemeService } from '../core/theme.service';
import { TicketAlertsService } from '../core/ticket-alerts.service';
import { IconComponent } from '../shared/icon.component';
import { LogoComponent } from '../shared/logo.component';
import { JalaliDateTimePipe } from '../shared/pipes';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, IconComponent, LogoComponent, JalaliDateTimePipe],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
})
export class ShellComponent implements OnInit, OnDestroy {
  private static readonly sidebarPrefKey = 'adliran.sidebar';
  private readonly compactQuery = window.matchMedia('(max-width: 900px)');

  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly alertsService = inject(TicketAlertsService);
  readonly theme = inject(ThemeService);

  readonly alerts = this.alertsService.alerts;
  readonly alertsOpen = signal(false);
  readonly alertCount = this.alertsService.unread;

  readonly compact = signal(this.compactQuery.matches);
  readonly sidebarOpen = signal(this.storedOpen());
  readonly userMenu = signal(false);

  readonly serviceGroups = SERVICE_GROUPS;
  readonly singleServices = SINGLE_SERVICES;
  readonly openGroups = signal<Record<string, boolean>>({ civil: true, criminal: false });

  readonly contentFull = computed(() => this.compact() || !this.sidebarOpen());

  private readonly onCompactChange = (event: MediaQueryListEvent) => {
    this.compact.set(event.matches);
    this.sidebarOpen.set(event.matches ? false : this.storedOpen());
  };

  constructor() {
    effect(() => {
      const lockScroll = this.compact() && this.sidebarOpen();
      document.body.style.overflow = lockScroll ? 'hidden' : '';
    });
  }

  ngOnInit() {
    this.auth.loadMe().subscribe({ error: () => undefined });
    this.compactQuery.addEventListener('change', this.onCompactChange);
    this.alertsService.start();
  }

  ngOnDestroy() {
    this.compactQuery.removeEventListener('change', this.onCompactChange);
    this.alertsService.stop();
    document.body.style.overflow = '';
  }

  toggleAlerts() {
    this.alertsOpen.update((value) => !value);
    this.userMenu.set(false);
  }

  closeAlerts() {
    this.alertsOpen.set(false);
  }

  isSeen(alert: CitizenTicketAlert): boolean {
    return this.alertsService.isSeen(alert);
  }

  openAlert(alert: CitizenTicketAlert) {
    this.alertsService.markSeen(alert);
    this.closeAlerts();
    void this.router.navigate(['/requests', alert.requestId, 'wizard', alert.step]);
  }

  markAllSeen() {
    this.alertsService.markAllSeen();
  }

  toggleSidebar() {
    this.setSidebarOpen(!this.sidebarOpen());
  }

  collapseSidebar() {
    this.setSidebarOpen(false);
  }

  toggleMenu() {
    this.userMenu.update((value) => !value);
  }

  toggleGroup(key: string) {
    this.openGroups.update((value) => ({ ...value, [key]: !value[key] }));
  }

  groupActive(group: ServiceGroup) {
    const url = this.router.url;
    return group.items.some((item) => !item.soon && url.startsWith(item.path));
  }

  @HostListener('document:keydown.escape')
  onEscape() {
    this.closeMenus();
  }

  closeMenus() {
    this.userMenu.set(false);
    this.alertsOpen.set(false);
    if (this.compact()) {
      this.sidebarOpen.set(false);
    }
  }

  logout() {
    this.auth.logout();
  }

  refresh() {
    window.location.reload();
  }

  initials() {
    const user = this.auth.user();
    const name = user?.firstName?.trim() || user?.fullName?.trim() || 'ک';
    return name.charAt(0);
  }

  private setSidebarOpen(open: boolean) {
    this.sidebarOpen.set(open);
    if (!this.compact()) {
      localStorage.setItem(ShellComponent.sidebarPrefKey, open ? 'open' : 'collapsed');
    }
  }

  private storedOpen(): boolean {
    if (this.compactQuery.matches) {
      return false;
    }
    return localStorage.getItem(ShellComponent.sidebarPrefKey) !== 'collapsed';
  }
}
