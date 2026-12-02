import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

function homePath(role?: string): string {
  if (role === 'Admin') return '/admin';
  if (role === 'OfficeManager') return '/office/pool';
  return '/dashboard';
}

export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (!auth.token()) {
    return router.createUrlTree(['/login']);
  }

  if (auth.user()?.role === 'Admin') {
    return router.createUrlTree(['/admin']);
  }

  return true;
};

export const adminGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (!auth.token()) {
    return router.createUrlTree(['/login']);
  }

  if (auth.user()?.role !== 'Admin') {
    return router.createUrlTree([homePath(auth.user()?.role)]);
  }

  return true;
};

export const managerGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (!auth.token()) {
    return router.createUrlTree(['/login']);
  }

  if (auth.user()?.role !== 'OfficeManager') {
    return router.createUrlTree([homePath(auth.user()?.role)]);
  }

  return true;
};

export const guestGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (auth.token()) {
    return router.createUrlTree([homePath(auth.user()?.role)]);
  }

  return true;
};
