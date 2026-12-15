import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { barLayout, positionOf } from '@/pages/market/focus/valuation-layout';
import { ValuationBar } from '@/pages/market/focus/valuation-bar';

const range = { pessimistic: 8, base: 12, optimistic: 15, currency: 'EUR' };

describe('where the price sits against the range', () => {
  it('is below, inside or above, and unknown without a price', () => {
    expect(positionOf({ ...range, price: 6 })).toBe('belowPessimistic');
    expect(positionOf({ ...range, price: 8 })).toBe('withinRange');
    expect(positionOf({ ...range, price: 10 })).toBe('withinRange');
    expect(positionOf({ ...range, price: 15 })).toBe('withinRange');
    expect(positionOf({ ...range, price: 16 })).toBe('aboveOptimistic');
    expect(positionOf({ ...range, price: null })).toBeNull();
  });

  it('is drawn on a scale that always holds the price, so a price outside the range is still seen', () => {
    for (const price of [2, 10, 30]) {
      const layout = barLayout({ ...range, price });
      expect(layout.price).toBeGreaterThan(0);
      expect(layout.price).toBeLessThan(100);
      expect(layout.pessimistic).toBeLessThan(layout.base);
      expect(layout.base).toBeLessThan(layout.optimistic);
    }
    expect(barLayout({ ...range, price: 2 }).price!).toBeLessThan(barLayout({ ...range, price: 2 }).pessimistic);
    expect(barLayout({ ...range, price: 30 }).price!).toBeGreaterThan(barLayout({ ...range, price: 30 }).optimistic);
    expect(barLayout({ ...range, price: null }).price).toBeNull();
  });

  it('does not divide by zero when the three values are the same', () => {
    expect(barLayout({ pessimistic: 10, base: 10, optimistic: 10, price: 10 }).base).toBe(50);
  });
});

describe('ValuationBar', () => {
  it.each([
    [6, 'below the lowest value'],
    [10, 'inside the range'],
    [20, 'above the highest value']
  ])('says in words where a price of %s sits', (price, words) => {
    render(<ValuationBar range={{ ...range, price }} />);
    const bar = screen.getByRole('img');
    expect(bar).toHaveAccessibleName(new RegExp(words));
    expect(bar).toHaveAccessibleName(/8,00 EUR to 15,00 EUR/);
    expect(screen.getByTestId('price-marker')).toBeInTheDocument();
  });

  it('draws no marker, and says so, when there is no price', () => {
    render(<ValuationBar range={{ ...range, price: null }} size="full" />);
    expect(screen.queryByTestId('price-marker')).not.toBeInTheDocument();
    expect(screen.getByRole('img')).toHaveAccessibleName(/Valuation range from 8,00 EUR to 15,00 EUR/);
    expect(screen.getByText(/Low 8,00 · Base 12,00 · High 15,00 EUR/)).toBeInTheDocument();
  });

  it('is neutral: no green and no red', () => {
    const { container } = render(<ValuationBar range={{ ...range, price: 30 }} />);
    expect(container.innerHTML).not.toMatch(/emerald|green|red|destructive|amber/);
  });
});
