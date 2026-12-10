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
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { CitizenTicketAlert } from '../core/models';
import { SERVICE_GROUPS, SINGLE_SERVICES, ServiceGroup } from '../core/services-menu';
import { ToastService } from '../core/toast.service';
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
  private static readonly ticketSeenKey = 'adliran.ticketSeen';
  private readonly compactQuery = window.matchMedia('(max-width: 900px)');

  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly alerts = signal<CitizenTicketAlert[]>([]);
  readonly alertsOpen = signal(false);
  readonly seen = signal<Record<string, string>>(this.loadSeen());
  readonly alertCount = computed(
    () => this.alerts().filter((alert) => this.seen()[alert.ticketId] !== alert.updatedAt).length,
  );
  private lastAlertCount: number | null = null;
  private alertTimer?: number;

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
    this.loadAlerts();
    this.alertTimer = window.setInterval(() => {
      if (document.visibilityState === 'visible') this.loadAlerts();
    }, 30000);
  }

  ngOnDestroy() {
    this.compactQuery.removeEventListener('change', this.onCompactChange);
    if (this.alertTimer) window.clearInterval(this.alertTimer);
    document.body.style.overflow = '';
  }

  loadAlerts() {
    this.api.ticketAlerts().subscribe({
      next: (result) => {
        this.alerts.set(result.items);
        const unread = result.items.filter((alert) => this.seen()[alert.ticketId] !== alert.updatedAt).length;
        const previous = this.lastAlertCount;
        this.lastAlertCount = unread;
        if (previous !== null && unread > previous) {
          const diff = (unread - previous).toLocaleString('fa-IR');
          this.toast.info(`🔔 ${diff} پاسخ تازه از دفتر قضایی در تیکت‌های شما ثبت شد.`);
        }
      },
      error: () => undefined,
    });
  }

  toggleAlerts() {
    this.alertsOpen.update((value) => !value);
    this.userMenu.set(false);
  }

  closeAlerts() {
    this.alertsOpen.set(false);
  }

  isSeen(alert: CitizenTicketAlert): boolean {
    return this.seen()[alert.ticketId] === alert.updatedAt;
  }

  openAlert(alert: CitizenTicketAlert) {
    this.markSeen(alert);
    this.closeAlerts();
    void this.router.navigate(['/requests', alert.requestId, 'wizard', alert.step]);
  }

  markAllSeen() {
    const map = { ...this.seen() };
    for (const alert of this.alerts()) {
      map[alert.ticketId] = alert.updatedAt;
    }
    this.persistSeen(map);
  }

  private markSeen(alert: CitizenTicketAlert) {
    this.persistSeen({ ...this.seen(), [alert.ticketId]: alert.updatedAt });
  }

  private persistSeen(map: Record<string, string>) {
    this.seen.set(map);
    try {
      localStorage.setItem(ShellComponent.ticketSeenKey, JSON.stringify(map));
    } catch {
      /* ذخیره‌سازی محلی در دسترس نیست. */
    }
  }

  private loadSeen(): Record<string, string> {
    try {
      return JSON.parse(localStorage.getItem(ShellComponent.ticketSeenKey) ?? '{}') as Record<string, string>;
    } catch {
      return {};
    }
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
