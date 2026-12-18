import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AiInsight } from '../../core/models';
import { AiPanel } from './ai-panel';

const insight: AiInsight = {
  id: 'i1', summary: 'The customer is waiting for a decision.', sentiment: 'Negative', sentimentScore: -0.6, suggestedReply: 'Hello, we are looking into it.',
  nextBestActions: [{ action: 'Request missing KYC', reason: 'Aadhaar is missing.', priority: 'High' }], modelId: 'fake', createdAt: '2026-12-14T10:00:00Z', isStale: false,
};

describe('AiPanel', () => {
  let fixture: ComponentFixture<AiPanel>;
  const text = () => (fixture.nativeElement as HTMLElement).textContent;
  const button = (name: string) =>
    [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')].find((b) => b.textContent.includes(name))!;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    fixture = TestBed.createComponent(AiPanel);
    fixture.componentRef.setInput('ticketId', 't1');
    fixture.componentRef.setInput('insight', null);
  });

  it('asks the API for an analysis and hands it to the page', async () => {
    const received: AiInsight[] = [];
    fixture.componentInstance.analysed.subscribe((value) => received.push(value));
    await fixture.whenStable();

    button('Analyse with AI').click();
    TestBed.inject(HttpTestingController).expectOne({ method: 'POST', url: '/api/v1/ai/tickets/t1/analyze' }).flush(insight);
    await fixture.whenStable();

    expect(received).toEqual([insight]);
  });

  it('shows the analysis and passes on the reply as the agent edited it', async () => {
    const used: string[] = [];
    fixture.componentInstance.useReply.subscribe((value) => used.push(value));
    fixture.componentRef.setInput('insight', insight);
    await fixture.whenStable();

    expect(text()).toContain('The customer is waiting for a decision.');
    expect(text()).toContain('Negative');
    expect(text()).toContain('Request missing KYC');

    const box = (fixture.nativeElement as HTMLElement).querySelector('textarea')!;
    expect(box.value).toBe(insight.suggestedReply);
    box.value = 'Hello Ravi, we are looking into it.';
    box.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    button('Use reply').click();

    expect(used).toEqual(['Hello Ravi, we are looking into it.']);
  });

  it('explains a failed analysis', async () => {
    await fixture.whenStable();
    button('Analyse with AI').click();
    TestBed.inject(HttpTestingController).expectOne('/api/v1/ai/tickets/t1/analyze')
      .flush({ detail: 'The AI assistant is not available right now.' }, { status: 503, statusText: 'Unavailable' });
    await fixture.whenStable();

    expect(text()).toContain('The AI assistant is not available right now.');
  });
});
