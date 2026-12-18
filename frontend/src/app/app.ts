import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth.service';
import { ThemeService } from './core/theme.service';
import { HelpChat } from './layout/help-chat';
import { NotificationBell } from './layout/notification-bell';
import { Avatar } from './shared/avatar';

interface NavLink { path: string; text: string; icon: string; exact?: boolean; }

const PUBLIC: NavLink[] = [{ path: '/products', text: 'Products', icon: 'storefront' }];
const CUSTOMER: NavLink[] = [
  { path: '/app', text: 'Dashboard', icon: 'space_dashboard', exact: true },
  { path: '/products', text: 'Products', icon: 'storefront' },
  { path: '/app/applications', text: 'My applications', icon: 'description' },
  { path: '/app/tickets', text: 'Support', icon: 'support_agent' },
];
const AGENT: NavLink[] = [
  { path: '/agent/applications', text: 'Applications', icon: 'fact_check' },
  { path: '/agent/tickets', text: 'Tickets', icon: 'forum' },
  { path: '/agent/analytics', text: 'Analytics', icon: 'insights' },
];
const ADMIN: NavLink[] = [...AGENT, { path: '/admin/products', text: 'Products', icon: 'storefront' }, { path: '/admin/users', text: 'Users', icon: 'group' },
  { path: '/admin/audit', text: 'Audit log', icon: 'history' }, { path: '/admin/settings', text: 'Settings', icon: 'settings' },
];

@Component({
  selector: 'app-root',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Avatar, HelpChat, MatButtonModule, MatIcon, MatMenuModule, NotificationBell, RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);
  protected readonly links = computed(() => {
    switch (this.auth.role()) {
      case 'Customer': return CUSTOMER;
      case 'Agent': return AGENT;
      case 'Admin': return ADMIN;
      default: return PUBLIC;
    }
  });
}
