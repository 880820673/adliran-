import { Component, OnInit, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { IconComponent } from '../shared/icon.component';
import { LogoComponent } from '../shared/logo.component';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, IconComponent, LogoComponent],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
})
export class ShellComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly mobileMenu = signal(false);
  readonly userMenu = signal(false);

  ngOnInit() {
    this.auth.loadMe().subscribe({ error: () => undefined });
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

  initials() {
    const user = this.auth.user();
    const name = user?.firstName?.trim() || user?.fullName?.trim() || 'ک';
    return name.charAt(0);
  }
}
