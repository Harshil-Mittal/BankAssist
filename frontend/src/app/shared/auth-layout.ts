import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { MatIcon } from '@angular/material/icon';

/** The sign-in and registration pages: the form in a card, with a short summary beside it on wide screens. */
@Component({
  selector: 'app-auth-layout',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatIcon],
  template: `
    <div class="card">
      <div class="form"><ng-content /></div>
      <div class="side">
        <h2>{{ lead() }}</h2>
        <ul>
          <li><mat-icon>timeline</mat-icon>Follow your application from submission to decision</li>
          <li><mat-icon>lock</mat-icon>Your documents are encrypted and kept private</li>
          <li><mat-icon>support_agent</mat-icon>Our support team answers every request</li>
        </ul>
      </div>
    </div>
  `,
  styles: `
    :host { display: grid; place-items: center; padding: 48px 20px; min-height: calc(100dvh - 110px); }
    .card { width: 100%; max-width: 900px; display: grid; grid-template-columns: 1.2fr 1fr; background: var(--surface); border: 1px solid var(--line); border-radius: var(--radius); overflow: hidden; }
    .form { padding: 36px 40px; }
    .side { background: var(--surface-2); border-left: 1px solid var(--line); padding: 36px 32px; display: grid; align-content: center; gap: 20px; }
    h2 { color: var(--brand); }
    ul { list-style: none; margin: 0; padding: 0; display: grid; gap: 14px; color: var(--text-2); }
    li { display: flex; gap: 12px; }
    mat-icon { flex: none; color: var(--brand); font-size: 20px; width: 20px; height: 20px; margin-top: 1px; }
    @media (max-width: 760px) { :host { padding: 20px 12px; place-items: start center; } .card { grid-template-columns: minmax(0, 1fr); } .side { display: none; } .form { padding: 24px 20px; } }
  `,
})
export class AuthLayout {
  readonly lead = input.required<string>();
}
