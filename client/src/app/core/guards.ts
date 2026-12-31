import { inject } from '@angular/core';
import { ActivatedRouteSnapshot, CanActivateFn, Router, RouterStateSnapshot } from '@angular/router';
import { AuthService } from './auth.service';

function homePath(role?: string): string {
  if (role === 'Admin') return '/admin';
  if (role === 'OfficeManager') return '/office/pool';
  return '/dashboard';
}

function safeReturnUrl(url: string | null): string | null {
  if (!url) return null;
  if (!url.startsWith('/') || url.startsWith('//') || url.startsWith('/login')) return null;
  return url;
}

export const authGuard: CanActivateFn = (_route, state: RouterStateSnapshot) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (!auth.token()) {
    return router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
  }

  if (auth.user()?.role === 'Admin') {
    return router.createUrlTree(['/admin']);
  }

  return true;
};

export const adminGuard: CanActivateFn = (_route, state: RouterStateSnapshot) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (!auth.token()) {
    return router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
  }

  if (auth.user()?.role !== 'Admin') {
    return router.createUrlTree([homePath(auth.user()?.role)]);
  }

  return true;
};

export const managerGuard: CanActivateFn = (_route, state: RouterStateSnapshot) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (!auth.token()) {
    return router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
  }

  if (auth.user()?.role !== 'OfficeManager') {
    return router.createUrlTree([homePath(auth.user()?.role)]);
  }

  return true;
};

export const guestGuard: CanActivateFn = (route: ActivatedRouteSnapshot) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (auth.token()) {
    const role = auth.user()?.role;
    const returnUrl = safeReturnUrl(route.queryParamMap.get('returnUrl'));
    if (returnUrl && (role !== 'Admin' || returnUrl.startsWith('/admin'))) {
      return router.parseUrl(returnUrl);
    }
    return router.createUrlTree([homePath(role)]);
  }

  return true;
};
