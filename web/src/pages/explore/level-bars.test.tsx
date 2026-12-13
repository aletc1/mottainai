import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { describe, expect, it } from 'vitest';
import { LevelBars, type Bar } from './level-bars';

const bars: Bar[] = [
  { key: 'a', name: 'Compra de vehículo', color: null, value: 800, count: 2, to: '/explore?node=a' },
  { key: 'b', name: 'Combustible', color: null, value: 200, count: 9, to: '/explore?node=b' }
];

const renderBars = (props: { whole?: number; parentName?: string }) =>
  render(
    <MemoryRouter>
      <LevelBars bars={bars} currency="EUR" total={1000} {...props} />
    </MemoryRouter>
  );

describe('LevelBars', () => {
  it('gives the share of the parent and the share of everything below the first level', () => {
    renderBars({ whole: 5000, parentName: 'Transporte' });
    const row = screen.getByRole('link', { name: /Compra de vehículo/ });
    expect(row).toHaveTextContent('80 % of Transporte');
    expect(row).toHaveTextContent('16 % of all');
    expect(screen.getByRole('link', { name: /Combustible/ })).toHaveTextContent('20 % of Transporte · 4 % of all');
  });

  it('gives a single share at the first level, where the parent is everything', () => {
    renderBars({ whole: 1000 });
    const row = screen.getByRole('link', { name: /Compra de vehículo/ });
    expect(row).toHaveTextContent('· 80 %');
    expect(row).not.toHaveTextContent('of all');
  });
});
