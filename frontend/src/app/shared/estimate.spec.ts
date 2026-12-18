import { maturityValue, monthlyInstalment } from './estimate';


describe('monthlyInstalment', () => {
  it('matches the standard reducing-balance figure', () => {
    // ₹1,00,000 at 12% for 12 months is ₹8,884.88 a month.
    expect(monthlyInstalment(100_000, 12, 12)).toBeCloseTo(8884.88, 1);
  });

  it('splits the amount evenly when there is no interest', () => {
    expect(monthlyInstalment(12_000, 0, 12)).toBe(1000);
  });

  it('returns zero for an empty amount or term', () => {
    expect(monthlyInstalment(0, 10, 12)).toBe(0);
    expect(monthlyInstalment(1000, 10, 0)).toBe(0);
  });
});

describe('maturityValue', () => {
  it('compounds every quarter', () => {
    // ₹1,00,000 at 8% for a year: 1,00,000 × 1.02⁴.
    expect(maturityValue(100_000, 8, 12)).toBeCloseTo(108_243.22, 1);
  });

  it('returns zero for an empty amount', () => {
    expect(maturityValue(0, 8, 12)).toBe(0);
  });
});
