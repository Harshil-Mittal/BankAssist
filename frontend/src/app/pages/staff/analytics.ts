import { PercentPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { Analytics, AnalyticsDays, DayCount, ProductBreakdown } from '../../core/models';
import { latest } from '../../core/latest';
import { LabelPipe } from '../../shared/label.pipe';
import { LoadState } from '../../shared/load-state';

const PERIODS: AnalyticsDays[] = [7, 30, 90];

// The line chart is drawn in this coordinate space and scaled to the width of the panel.
const W = 720, H = 220, LEFT = 36, RIGHT = 12, TOP = 12, BOTTOM = 28;

interface Bar { label: string; value: number; }

/** Rounds the top of an axis up to 1, 2 or 5 times a power of ten, so gridlines fall on round numbers. */
function niceMax(value: number): number {
  if (value <= 4) return 4;
  const power = 10 ** Math.floor(Math.log10(value));
  return [1, 2, 2.5, 5, 10].map((step) => step * power).find((nice) => nice >= value)!;
}

const dayLabel = (date: string, withYear = false) =>
  new Date(`${date}T00:00:00`).toLocaleDateString('en-IN', { day: 'numeric', month: 'short', year: withYear ? 'numeric' : undefined });

/** A horizontal bar chart with the value at the end of each bar. */
@Component({
  selector: 'app-bars',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LabelPipe],
  template: `
    @if (total() === 0) { <p class="muted small none">{{ empty() }}</p> }
    @else {
      <ul>
        @for (bar of bars(); track bar.label) {
          <li tabindex="0" [attr.aria-label]="(bar.label | label) + ': ' + bar.value">
            <span class="name">{{ bar.label | label }}</span>
            <span class="track"><span class="fill" [style.width.%]="bar.value / max() * 100"></span></span>
            <span class="value">{{ bar.value }}</span>
            <span class="tip" role="tooltip"><strong>{{ bar.label | label }}</strong> {{ bar.value }} · {{ share(bar.value) }}</span>
          </li>
        }
      </ul>
    }
  `,
  styles: `
    ul { list-style: none; margin: 0; padding: 0; display: grid; gap: 4px; }
    li { position: relative; display: grid; grid-template-columns: 9.5em minmax(0, 1fr) 3em; align-items: center; gap: 10px; padding: 5px 4px; border-radius: 6px; outline-offset: 0; }
    li:hover, li:focus-visible { background: var(--surface-2); }
    .name { color: var(--text-2); font-size: .9rem; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .track { height: 14px; }
    .fill { display: block; height: 100%; min-width: 2px; background: var(--series-1); border-radius: 0 4px 4px 0; }
    .value { font-variant-numeric: tabular-nums; font-weight: 600; }
    .tip { display: none; position: absolute; z-index: 2; left: 9.5em; bottom: calc(100% - 2px); padding: 6px 10px; border-radius: 6px; white-space: nowrap;
      background: var(--brand); color: var(--on-brand); font-size: .82rem; box-shadow: 0 4px 14px rgb(0 0 0 / .18); pointer-events: none; }
    li:hover .tip, li:focus-visible .tip { display: block; }
    .none { margin: 8px 0; }
  `,
})
export class Bars {
  readonly bars = input.required<Bar[]>();
  readonly empty = input('Nothing to show yet.');
  protected readonly total = computed(() => this.bars().reduce((sum, bar) => sum + bar.value, 0));
  protected readonly max = computed(() => Math.max(1, ...this.bars().map((bar) => bar.value)));
  protected share = (value: number) => `${Math.round((value / this.total()) * 100)}%`;
}

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Bars, LabelPipe, LoadState, MatIcon, PercentPipe],
  template: `
    <div class="page">
      <div class="row head">
        <div class="grow"><h1>Analytics</h1>
          <p class="muted">How applications and support are going.
            @if (data(); as d) { {{ fromLabel() }} to today. }</p></div>
        <div class="periods" role="group" aria-label="Period">
          @for (period of periods; track period) {
            <button type="button" [attr.aria-pressed]="days() === period" (click)="days.set(period)">{{ period }} days</button>
          }
        </div>
      </div>

      <app-load-state [of]="analytics" />

      @if (data(); as d) {
        <section class="kpis" aria-label="Key figures">
          <div class="kpi"><span class="label">Applications received</span><strong>{{ d.kpis.applicationsReceived }}</strong>
            <span class="muted small">{{ d.kpis.decisions }} decided in the period</span></div>
          <div class="kpi"><span class="label">Approval rate</span>
            <strong>{{ d.kpis.approvalRate === null ? '–' : (d.kpis.approvalRate | percent: '1.0-0') }}</strong>
            <span class="muted small">of decisions in the period</span></div>
          <div class="kpi"><span class="label">Time to decision</span>
            @let decision = duration(d.kpis.averageDecisionDays === null ? null : d.kpis.averageDecisionDays * 24);
            <strong>{{ decision.value }}<small> {{ decision.unit }}</small></strong>
            <span class="muted small">average, submission to decision</span></div>
          <div class="kpi"><span class="label">Awaiting a decision</span><strong>{{ d.kpis.pendingApplications }}</strong>
            <span class="muted small">applications right now</span></div>
          <div class="kpi"><span class="label">Open tickets</span><strong>{{ d.kpis.openTickets }}</strong>
            <span class="muted small">{{ d.kpis.ticketsOpened }} opened in the period</span></div>
          <div class="kpi"><span class="label">First response</span>
            @let response = duration(d.kpis.averageFirstResponseHours);
            <strong>{{ response.value }}<small> {{ response.unit }}</small></strong>
            <span class="muted small">average for tickets in the period</span></div>
          <div class="kpi"><span class="label">New customers</span><strong>{{ d.kpis.newCustomers }}</strong>
            <span class="muted small">registered in the period</span></div>
          <div class="kpi"><span class="label">Customer satisfaction</span>
            @if (d.kpis.averageRating !== null) {
              <strong>{{ d.kpis.averageRating }}<small> out of 5</small></strong>
              <span class="muted small">from {{ d.kpis.ratings }} {{ d.kpis.ratings === 1 ? 'rating' : 'ratings' }} of resolved requests</span>
            } @else {
              <strong>–</strong><span class="muted small">no ratings in the period yet</span>
            }</div>
        </section>

        <section class="panel chart-panel" aria-labelledby="trend-title">
          <div class="row">
            <h2 id="trend-title" class="grow">Applications per day</h2>
            <span class="legend"><i class="key s1"></i>Received</span>
            <span class="legend"><i class="key s2"></i>Decided</span>
          </div>
          <div class="plot" (mouseleave)="hover.set(null)">
            <svg [attr.viewBox]="'0 0 ' + w + ' ' + h" role="img" [attr.aria-label]="trendSummary()">
              @for (tick of yTicks(); track tick.value) {
                <line class="grid" [attr.x1]="left" [attr.x2]="w - right" [attr.y1]="tick.y" [attr.y2]="tick.y" />
                <text class="axis" [attr.x]="left - 8" [attr.y]="tick.y + 4" text-anchor="end">{{ tick.value }}</text>
              }
              @for (tick of xTicks(); track tick.date) {
                <text class="axis" [attr.x]="tick.x" [attr.y]="h - 8" text-anchor="middle">{{ tick.label }}</text>
              }
              @if (hover(); as i) {
                <line class="crosshair" [attr.x1]="x(i)" [attr.x2]="x(i)" [attr.y1]="top" [attr.y2]="h - bottom" />
              }
              <path class="line s1" [attr.d]="path('received')" />
              <path class="line s2" [attr.d]="path('decided')" />
              @if (hover(); as i) {
                <circle class="dot s1" [attr.cx]="x(i)" [attr.cy]="y(d.applicationsByDay[i].received)" r="4.5" />
                <circle class="dot s2" [attr.cx]="x(i)" [attr.cy]="y(d.applicationsByDay[i].decided)" r="4.5" />
              }
              @for (day of d.applicationsByDay; track day.date; let i = $index) {
                <rect class="hit" [attr.x]="x(i) - step() / 2" [attr.width]="step()" [attr.y]="top" [attr.height]="h - top - bottom"
                  (mouseenter)="hover.set(i)" />
              }
            </svg>
            @if (hover(); as i) {
              <div class="tip" [style.left.%]="x(i) / w * 100" [class.flip]="x(i) > w * .7">
                <strong>{{ day(d.applicationsByDay[i].date) }}</strong>
                <span><i class="key s1"></i>Received <b>{{ d.applicationsByDay[i].received }}</b></span>
                <span><i class="key s2"></i>Decided <b>{{ d.applicationsByDay[i].decided }}</b></span>
              </div>
            }
          </div>
          <details>
            <summary>Show as a table</summary>
            <div class="table-wrap"><table>
              <thead><tr><th scope="col">Day</th><th scope="col" class="num">Received</th><th scope="col" class="num">Decided</th></tr></thead>
              <tbody>
                @for (day of d.applicationsByDay; track day.date) {
                  <tr><td>{{ dayLong(day.date) }}</td><td class="num">{{ day.received }}</td><td class="num">{{ day.decided }}</td></tr>
                }
              </tbody>
            </table></div>
          </details>
        </section>

        <div class="grid-2">
          <section class="panel" aria-labelledby="product-title">
            <div class="row wrap">
              <h2 id="product-title" class="grow">Outcomes by product</h2>
              <span class="legend"><i class="key s1"></i>Approved</span>
              <span class="legend"><i class="key s2"></i>Rejected</span>
              <span class="legend"><i class="key s3"></i>In progress</span>
              <span class="legend"><i class="key off"></i>Withdrawn</span>
            </div>
            <p class="muted small">Applications received in the period, by where they are now.</p>
            @if (!d.applicationsByProduct.length) { <p class="muted small">No applications in this period.</p> }
            <ul class="stacks">
              @for (product of d.applicationsByProduct; track product.product) {
                <li>
                  <div class="row"><span class="grow">{{ product.product }}</span><span class="num">{{ product.received }}</span></div>
                  <div class="stack-bar" [style.width.%]="product.received / productMax() * 100">
                    @for (part of parts(product); track part.key) {
                      @if (part.value) {
                        <span tabindex="0" [class]="'seg ' + part.key" [style.flex-grow]="part.value"
                          [attr.aria-label]="product.product + ', ' + part.label + ': ' + part.value">
                          <span class="tip seg-tip" role="tooltip"><strong>{{ part.label }}</strong> {{ part.value }} of {{ product.received }}</span>
                        </span>
                      }
                    }
                  </div>
                </li>
              }
            </ul>
          </section>

          <section class="panel" aria-labelledby="pipeline-title">
            <h2 id="pipeline-title">Applications by status</h2>
            <p class="muted small">Every application, where it is right now.</p>
            <app-bars [bars]="pipeline()" empty="No applications yet." />
          </section>

          <section class="panel" aria-labelledby="priority-title">
            <h2 id="priority-title">Open tickets by priority</h2>
            <p class="muted small">Tickets not yet resolved.</p>
            <app-bars [bars]="priorities()" empty="No open tickets." />
          </section>

          <section class="panel" aria-labelledby="sentiment-title">
            <h2 id="sentiment-title">Customer sentiment</h2>
            <p class="muted small">From the latest AI analysis of each ticket opened in the period.</p>
            @if (sentimentTotal() === 0) { <p class="muted small">No tickets have been analysed in this period.</p> }
            @else {
              <div class="sentiment" role="img" [attr.aria-label]="sentimentSummary()">
                @for (part of sentiment(); track part.key) {
                  @if (part.value) { <span [class]="'seg ' + part.key" [style.flex-grow]="part.value"></span> }
                }
              </div>
              <ul class="sentiment-keys">
                @for (part of sentiment(); track part.key) {
                  <li><i [class]="'key ' + part.key"></i><mat-icon>{{ part.icon }}</mat-icon>{{ part.label }}
                    <b>{{ part.value }}</b><span class="muted">{{ part.value / sentimentTotal() | percent }}</span></li>
                }
              </ul>
            }
          </section>
        </div>

        <details class="panel">
          <summary>Show breakdowns as tables</summary>
          <div class="tables">
            <table>
              <caption>Outcomes by product</caption>
              <thead><tr><th scope="col">Product</th><th scope="col" class="num">Received</th><th scope="col" class="num">Approved</th><th scope="col" class="num">Rejected</th></tr></thead>
              <tbody>@for (p of d.applicationsByProduct; track p.product) {
                <tr><td>{{ p.product }}</td><td class="num">{{ p.received }}</td><td class="num">{{ p.approved }}</td><td class="num">{{ p.rejected }}</td></tr>
              }</tbody>
            </table>
            <table>
              <caption>Tickets by status</caption>
              <thead><tr><th scope="col">Status</th><th scope="col" class="num">Tickets</th></tr></thead>
              <tbody>@for (s of d.ticketsByStatus; track s.status) {
                <tr><td>{{ s.status | label }}</td><td class="num">{{ s.count }}</td></tr>
              }</tbody>
            </table>
          </div>
        </details>
      }
    </div>
  `,
  styles: `
    :host {
      --series-1: #257de0; --series-2: #f47230; --series-3: #00b894;
      --positive: #257de0; --neutral: #b4bcc7; --negative: #ec4647;
    }
    :host-context(.dark) {
      --series-1: #338ced; --series-2: #e76624; --series-3: #00a888;
      --positive: #338ced; --neutral: #566275; --negative: #eb6263;
    }
    .head { align-items: flex-end; }
    .grow { flex: 1 1 260px; }
    .periods { display: inline-flex; border: 1px solid var(--line-strong); border-radius: 999px; padding: 3px; background: var(--surface); }
    .periods button { font: inherit; font-weight: 550; font-size: .9rem; border: 0; background: none; color: var(--text-2); padding: 6px 14px; border-radius: 999px; cursor: pointer; }
    .periods button[aria-pressed='true'] { background: var(--brand); color: var(--on-brand); }
    :host-context(.dark) .periods button[aria-pressed='true'] { background: var(--accent); }

    .kpis { display: grid; gap: 12px; grid-template-columns: repeat(4, minmax(0, 1fr)); }
    @media (max-width: 1100px) { .kpis { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
    .kpi { background: var(--surface); border: 1px solid var(--line); border-radius: var(--radius); padding: 14px 16px; display: grid; gap: 4px; align-content: start; }
    .kpi .label { font-size: .85rem; font-weight: 550; color: var(--text-2); }
    .kpi strong { font-size: 1.75rem; line-height: 1.15; font-variant-numeric: tabular-nums; color: var(--brand); }
    :host-context(.dark) .kpi strong { color: inherit; }
    .kpi small { font-size: .95rem; font-weight: 500; color: var(--muted); }

    .legend { display: inline-flex; align-items: center; gap: 6px; font-size: .85rem; color: var(--text-2); }
    .key { display: inline-block; width: 10px; height: 10px; border-radius: 3px; flex: none; }
    .key.s1, .seg.approved { background: var(--series-1); }
    .key.s2, .seg.rejected { background: var(--series-2); }
    .key.s3, .seg.pending { background: var(--series-3); }
    .key.off, .seg.withdrawn { background: var(--line-strong); }

    .chart-panel { display: grid; gap: 8px; }
    .plot { position: relative; }
    svg { display: block; width: 100%; height: auto; overflow: visible; }
    .grid { stroke: var(--line); stroke-width: 1; }
    .axis { fill: var(--muted); font-size: 11px; font-variant-numeric: tabular-nums; }
    .line { fill: none; stroke-width: 2; stroke-linejoin: round; stroke-linecap: round; }
    .line.s1 { stroke: var(--series-1); }
    .line.s2 { stroke: var(--series-2); }
    .dot { stroke: var(--surface); stroke-width: 2; }
    .dot.s1 { fill: var(--series-1); }
    .dot.s2 { fill: var(--series-2); }
    .crosshair { stroke: var(--line-strong); stroke-width: 1; }
    .hit { fill: transparent; }

    .tip { position: absolute; top: 0; transform: translateX(12px); display: grid; gap: 2px; padding: 8px 10px; border-radius: 6px; white-space: nowrap;
      background: var(--brand); color: var(--on-brand); font-size: .82rem; box-shadow: 0 4px 14px rgb(0 0 0 / .18); pointer-events: none; z-index: 2; }
    :host-context(.dark) .tip { background: #2a3547; }
    .tip.flip { transform: translateX(calc(-100% - 12px)); }
    .tip span { display: flex; align-items: center; gap: 6px; }
    .tip b { margin-left: auto; padding-left: 12px; font-variant-numeric: tabular-nums; }
    .tip .key { box-shadow: 0 0 0 1px rgb(255 255 255 / .6); }

    details summary { cursor: pointer; color: var(--accent); font-weight: 550; font-size: .9rem; padding: 4px 0; }
    details table { margin-top: 8px; }
    table { border-collapse: collapse; font-size: .9rem; }
    th, td { text-align: left; padding: 6px 12px 6px 0; border-bottom: 1px solid var(--line); }
    caption { text-align: left; font-weight: 600; padding: 8px 0 4px; }
    .num { text-align: right; font-variant-numeric: tabular-nums; }
    .table-wrap { max-height: 280px; overflow: auto; }
    .tables { display: flex; gap: 32px; flex-wrap: wrap; align-items: flex-start; }

    .grid-2 { display: grid; gap: 20px; grid-template-columns: repeat(2, minmax(0, 1fr)); }
    .grid-2 .panel { display: grid; gap: 8px; align-content: start; }
    .row.wrap { flex-wrap: wrap; }

    .stacks { list-style: none; margin: 4px 0 0; padding: 0; display: grid; gap: 14px; }
    .stacks li { display: grid; gap: 6px; font-size: .9rem; }
    .stack-bar { display: flex; gap: 2px; height: 14px; min-width: 6px; }
    .seg { position: relative; display: block; min-width: 3px; outline-offset: 2px; }
    .stack-bar .seg:first-child { border-radius: 4px 0 0 4px; }
    .stack-bar .seg:last-child { border-radius: 0 4px 4px 0; }
    .stack-bar .seg:only-child { border-radius: 4px; }
    .seg-tip { display: none; top: auto; bottom: calc(100% + 6px); left: 50%; transform: translateX(-50%); }
    .seg:hover .seg-tip, .seg:focus-visible .seg-tip { display: block; }

    .sentiment { display: flex; gap: 2px; height: 22px; margin-top: 4px; }
    .sentiment .seg:first-child { border-radius: 4px 0 0 4px; }
    .sentiment .seg:last-child { border-radius: 0 4px 4px 0; }
    .sentiment .seg:only-child { border-radius: 4px; }
    .seg.positive, .key.positive { background: var(--positive); }
    .seg.neutral, .key.neutral { background: var(--neutral); }
    .seg.negative, .key.negative { background: var(--negative); }
    .sentiment-keys { list-style: none; margin: 8px 0 0; padding: 0; display: grid; gap: 8px; }
    .sentiment-keys li { display: flex; align-items: center; gap: 8px; font-size: .9rem; }
    .sentiment-keys mat-icon { font-size: 18px; width: 18px; height: 18px; color: var(--icon); }
    .sentiment-keys b { margin-left: auto; font-variant-numeric: tabular-nums; }
    .sentiment-keys .muted { width: 3.5em; text-align: right; font-variant-numeric: tabular-nums; }

    @media (max-width: 900px) { .grid-2 { grid-template-columns: minmax(0, 1fr); } }
  `,
})
export class AnalyticsPage {
  protected readonly periods = PERIODS;
  protected readonly days = signal<AnalyticsDays>(30);
  protected readonly hover = signal<number | null>(null);
  protected readonly analytics = httpResource<Analytics>(() => ({ url: '/api/v1/analytics', params: { days: this.days() } }));
  /** Keeps the last figures on screen while a new period loads, so the page does not jump. */
  protected readonly data = latest(this.analytics);

  protected readonly w = W;
  protected readonly h = H;
  protected readonly left = LEFT;
  protected readonly right = RIGHT;
  protected readonly top = TOP;
  protected readonly bottom = BOTTOM;
  protected readonly day = (date: string) => dayLabel(date);
  protected readonly dayLong = (date: string) => dayLabel(date, true);

  private readonly series = computed(() => this.data()?.applicationsByDay ?? []);
  private readonly yMax = computed(() => niceMax(Math.max(0, ...this.series().flatMap((d) => [d.received, d.decided]))));
  protected readonly step = computed(() => (W - LEFT - RIGHT) / Math.max(1, this.series().length - 1));

  protected x = (i: number) => LEFT + i * this.step();
  protected y = (value: number) => TOP + (1 - value / this.yMax()) * (H - TOP - BOTTOM);
  protected path = (key: keyof Omit<DayCount, 'date'>) =>
    this.series().map((d, i) => `${i ? 'L' : 'M'}${this.x(i).toFixed(1)},${this.y(d[key]).toFixed(1)}`).join('');

  protected readonly yTicks = computed(() => [0, 0.25, 0.5, 0.75, 1].map((f) => ({ value: this.yMax() * f, y: this.y(this.yMax() * f) })));
  protected readonly xTicks = computed(() => {
    const days = this.series();
    const every = Math.ceil(days.length / 7);
    return days
      .map((d, i) => ({ date: d.date, label: dayLabel(d.date), x: this.x(i), i }))
      .filter((t) => (days.length - 1 - t.i) % every === 0);
  });
  protected readonly fromLabel = computed(() => (this.series().length ? dayLabel(this.series()[0].date, true) : ''));
  protected readonly trendSummary = computed(() => {
    const k = this.data()?.kpis;
    return k ? `Line chart of applications per day: ${k.applicationsReceived} received and ${k.decisions} decided over ${this.days()} days.` : '';
  });

  /** An average length of time, in whichever unit reads best. */
  protected duration(hours: number | null): { value: string; unit: string } {
    if (hours === null) return { value: '–', unit: '' };
    const round = (n: number) => (n < 10 ? Math.round(n * 10) / 10 : Math.round(n)).toString();
    if (hours < 1) { const m = Math.max(1, Math.round(hours * 60)); return { value: `${m}`, unit: m === 1 ? 'minute' : 'minutes' }; }
    if (hours < 48) return { value: round(hours), unit: 'hours' };
    return { value: round(hours / 24), unit: 'days' };
  }

  protected readonly productMax = computed(() => Math.max(1, ...(this.data()?.applicationsByProduct ?? []).map((p) => p.received)));
  protected parts = (p: ProductBreakdown) => [
    { key: 'approved', label: 'Approved', value: p.approved },
    { key: 'rejected', label: 'Rejected', value: p.rejected },
    { key: 'pending', label: 'In progress', value: Math.max(0, p.received - p.approved - p.rejected - p.withdrawn) },
    { key: 'withdrawn', label: 'Withdrawn', value: p.withdrawn },
  ];

  protected readonly pipeline = computed<Bar[]>(() => (this.data()?.applicationPipeline ?? []).map((s) => ({ label: s.status, value: s.count })));
  protected readonly priorities = computed<Bar[]>(() => (this.data()?.openTicketsByPriority ?? []).map((s) => ({ label: s.status, value: s.count })));

  protected readonly sentiment = computed(() => {
    const s = this.data()?.sentiment ?? { positive: 0, neutral: 0, negative: 0 };
    return [
      { key: 'positive', label: 'Positive', icon: 'sentiment_satisfied', value: s.positive },
      { key: 'neutral', label: 'Neutral', icon: 'sentiment_neutral', value: s.neutral },
      { key: 'negative', label: 'Negative', icon: 'sentiment_dissatisfied', value: s.negative },
    ];
  });
  protected readonly sentimentTotal = computed(() => this.sentiment().reduce((sum, part) => sum + part.value, 0));
  protected readonly sentimentSummary = computed(() =>
    `Sentiment: ${this.sentiment().map((part) => `${part.value} ${part.label.toLowerCase()}`).join(', ')}.`);
}
