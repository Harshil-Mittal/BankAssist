import { Routes } from '@angular/router';
import { guestOnly, requireRole } from './core/guards';

const customer = [requireRole('Customer')];
const staff = [requireRole('Agent', 'Admin')];
const admin = [requireRole('Admin')];

// Every page is loaded on demand, so customers never download the staff screens.
export const routes: Routes = [
  { path: '', pathMatch: 'full', title: 'BankAssist', loadComponent: () => import('./pages/public/home').then((m) => m.Home) },
  { path: 'products', title: 'Products | BankAssist', loadComponent: () => import('./pages/public/products').then((m) => m.Products) },
  { path: 'login', canActivate: [guestOnly], title: 'Sign in | BankAssist', loadComponent: () => import('./pages/public/login').then((m) => m.Login) },
  { path: 'register', canActivate: [guestOnly], title: 'Open an account | BankAssist', loadComponent: () => import('./pages/public/register').then((m) => m.Register) },
  { path: 'notifications', canActivate: [requireRole()], title: 'Notifications | BankAssist', loadComponent: () => import('./pages/notifications').then((m) => m.Notifications) },
  {
    path: 'app',
    canActivate: customer,
    children: [
      { path: '', pathMatch: 'full', title: 'Dashboard | BankAssist', loadComponent: () => import('./pages/customer/dashboard').then((m) => m.Dashboard) },
      { path: 'profile', title: 'Profile | BankAssist', loadComponent: () => import('./pages/customer/profile').then((m) => m.ProfilePage) },
      { path: 'apply', title: 'Apply | BankAssist', loadComponent: () => import('./pages/customer/apply').then((m) => m.Apply) },
      { path: 'applications', title: 'My applications | BankAssist', loadComponent: () => import('./pages/customer/applications').then((m) => m.Applications) },
      { path: 'applications/:id', title: 'Application | BankAssist', loadComponent: () => import('./pages/customer/application').then((m) => m.ApplicationPage) },
      { path: 'tickets', title: 'Support | BankAssist', loadComponent: () => import('./pages/customer/tickets').then((m) => m.Tickets) },
      { path: 'tickets/new', title: 'New request | BankAssist', loadComponent: () => import('./pages/customer/new-ticket').then((m) => m.NewTicket) },
      { path: 'tickets/:id', title: 'Support request | BankAssist', loadComponent: () => import('./pages/customer/ticket').then((m) => m.TicketPage) },
    ],
  },
  {
    path: 'agent',
    canActivate: staff,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'applications' },
      { path: 'applications', title: 'Application queue | BankAssist', loadComponent: () => import('./pages/staff/queue').then((m) => m.Queue) },
      { path: 'applications/:id', title: 'Review application | BankAssist', loadComponent: () => import('./pages/staff/review').then((m) => m.Review) },
      { path: 'tickets', title: 'Ticket inbox | BankAssist', loadComponent: () => import('./pages/staff/inbox').then((m) => m.Inbox) },
      { path: 'tickets/:id', title: 'Ticket | BankAssist', loadComponent: () => import('./pages/staff/ticket-workspace').then((m) => m.TicketWorkspace) },
    ],
  },
  {
    path: 'admin',
    canActivate: admin,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'products' },
      { path: 'products', title: 'Manage products | BankAssist', loadComponent: () => import('./pages/admin/manage-products').then((m) => m.ManageProducts) },
      { path: 'users', title: 'Manage users | BankAssist', loadComponent: () => import('./pages/admin/manage-users').then((m) => m.ManageUsers) },
    ],
  },
  { path: '**', title: 'Page not found | BankAssist', loadComponent: () => import('./pages/not-found').then((m) => m.NotFound) },
];
