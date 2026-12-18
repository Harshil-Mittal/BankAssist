import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Empty } from '../shared/empty';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Empty, RouterLink],
  template: `<div class="page narrow"><div class="panel"><app-empty icon="search_off" title="We could not find that page">The link may be old. <a routerLink="/">Go to the home page</a></app-empty></div></div>`,
})
export class NotFound {}
