import { Routes } from '@angular/router';
import { adminGuard, authGuard, guestGuard, managerGuard } from './core/guards';
import { ShellComponent } from './layout/shell.component';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./pages/landing/landing.component').then((m) => m.LandingComponent),
  },
  {
    path: 'download',
    loadComponent: () => import('./pages/download/download.component').then((m) => m.DownloadComponent),
  },
  {
    path: 'login',
    canActivate: [guestGuard],
    loadComponent: () => import('./pages/login/login.component').then((m) => m.LoginComponent),
  },
  {
    path: 'profile',
    canActivate: [authGuard],
    loadComponent: () => import('./pages/profile/profile.component').then((m) => m.ProfileComponent),
  },
  {
    path: '',
    component: ShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        loadComponent: () => import('./pages/dashboard/dashboard.component').then((m) => m.DashboardComponent),
      },
      {
        path: 'requests',
        loadComponent: () => import('./pages/requests/requests.component').then((m) => m.RequestsComponent),
      },
      {
        path: 'requests/new',
        loadComponent: () => import('./pages/new-request/new-request.component').then((m) => m.NewRequestComponent),
      },
      {
        path: 'coming-soon',
        loadComponent: () => import('./pages/coming-soon/coming-soon.component').then((m) => m.ComingSoonComponent),
      },
      {
        path: 'requests/new/:kind',
        loadComponent: () =>
          import('./pages/request-wizard/request-wizard.component').then((m) => m.RequestWizardComponent),
      },
      {
        path: 'requests/:id/wizard/:step',
        loadComponent: () =>
          import('./pages/request-wizard/request-wizard.component').then((m) => m.RequestWizardComponent),
      },
      {
        path: 'requests/:id',
        redirectTo: 'requests/:id/wizard/4',
      },
      {
        path: 'contacts',
        loadComponent: () => import('./pages/contacts/contacts.component').then((m) => m.ContactsComponent),
      },
      {
        path: 'verification',
        loadComponent: () =>
          import('./pages/verification/verification.component').then((m) => m.VerificationComponent),
      },
      {
        path: 'cartable',
        canActivate: [managerGuard],
        loadComponent: () => import('./pages/cartable/cartable.component').then((m) => m.CartableComponent),
      },
      {
        path: 'wallet',
        loadComponent: () => import('./pages/wallet/wallet.component').then((m) => m.WalletComponent),
      },
      {
        path: 'advisor',
        loadComponent: () => import('./pages/advisor/advisor.component').then((m) => m.AdvisorComponent),
      },
      {
        path: 'support',
        loadComponent: () => import('./pages/support/support.component').then((m) => m.SupportComponent),
      },
    ],
  },
  {
    path: 'office',
    canActivate: [managerGuard],
    loadComponent: () => import('./layout/office-shell.component').then((m) => m.OfficeShellComponent),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        loadComponent: () =>
          import('./pages/office/office-dashboard.component').then((m) => m.OfficeDashboardComponent),
      },
      {
        path: 'pool',
        data: { scope: 'pool' },
        loadComponent: () => import('./pages/office/office-list.component').then((m) => m.OfficeListComponent),
      },
      {
        path: 'requests',
        data: { scope: 'mine' },
        loadComponent: () => import('./pages/office/office-list.component').then((m) => m.OfficeListComponent),
      },
      {
        path: 'completed',
        data: { scope: 'completed' },
        loadComponent: () => import('./pages/office/office-list.component').then((m) => m.OfficeListComponent),
      },
      {
        path: 'requests/:id',
        loadComponent: () =>
          import('./pages/request-detail/request-detail.component').then((m) => m.RequestDetailComponent),
      },
      {
        path: 'tickets',
        loadComponent: () => import('./pages/office/office-tickets.component').then((m) => m.OfficeTicketsComponent),
      },
      {
        path: 'tickets/new',
        loadComponent: () => import('./pages/office/office-ticket-new.component').then((m) => m.OfficeTicketNewComponent),
      },
      {
        path: 'tickets/:id',
        loadComponent: () =>
          import('./pages/office/office-ticket-detail.component').then((m) => m.OfficeTicketDetailComponent),
      },
      {
        path: 'messages',
        loadComponent: () => import('./pages/office/office-messages.component').then((m) => m.OfficeMessagesComponent),
      },
      {
        path: 'reports',
        loadComponent: () => import('./pages/office/office-reports.component').then((m) => m.OfficeReportsComponent),
      },
      {
        path: 'performance',
        loadComponent: () =>
          import('./pages/office/office-performance.component').then((m) => m.OfficePerformanceComponent),
      },
      {
        path: 'account',
        loadComponent: () => import('./pages/office/office-account.component').then((m) => m.OfficeAccountComponent),
      },
    ],
  },
  {
    path: 'admin',
    canActivate: [adminGuard],
    loadComponent: () => import('./layout/admin-shell.component').then((m) => m.AdminShellComponent),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        loadComponent: () => import('./pages/admin/admin-dashboard.component').then((m) => m.AdminDashboardComponent),
      },
      {
        path: 'users',
        loadComponent: () => import('./pages/admin/admin-users.component').then((m) => m.AdminUsersComponent),
      },
      {
        path: 'requests',
        loadComponent: () => import('./pages/admin/admin-requests.component').then((m) => m.AdminRequestsComponent),
      },
      {
        path: 'requests/:id',
        loadComponent: () =>
          import('./pages/admin/admin-request-detail.component').then((m) => m.AdminRequestDetailComponent),
      },
      {
        path: 'offices',
        loadComponent: () => import('./pages/admin/admin-offices.component').then((m) => m.AdminOfficesComponent),
      },
      {
        path: 'claim-subjects',
        loadComponent: () =>
          import('./pages/admin/admin-claim-subjects.component').then((m) => m.AdminClaimSubjectsComponent),
      },
      {
        path: 'audit',
        loadComponent: () => import('./pages/admin/admin-audit.component').then((m) => m.AdminAuditComponent),
      },
      {
        path: 'verifications',
        loadComponent: () =>
          import('./pages/admin/admin-verifications.component').then((m) => m.AdminVerificationsComponent),
      },
      {
        path: 'ai-usage',
        loadComponent: () =>
          import('./pages/admin/admin-ai-usage.component').then((m) => m.AdminAiUsageComponent),
      },
    ],
  },
  { path: '**', redirectTo: 'dashboard' },
];
