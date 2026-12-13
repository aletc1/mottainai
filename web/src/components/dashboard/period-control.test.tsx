import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter, useLocation } from 'react-router';
import { describe, expect, it } from 'vitest';
import { PeriodControl } from './period-control';

function Where() {
  const location = useLocation();
  return <p data-testid="where">{location.search}</p>;
}

function renderAt(search: string) {
  // The control reads the family's time zone from the session.
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[`/${search}`]}>
        <PeriodControl />
        <Where />
      </MemoryRouter>
    </QueryClientProvider>
  );
}

describe('PeriodControl', () => {
  it('steps back and forward through months, keeping the choice in the address', () => {
    renderAt('?p=2026-03');
    expect(screen.getByText('marzo de 2026')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Previous period' }));
    expect(screen.getByTestId('where')).toHaveTextContent('?p=2026-02');

    fireEvent.click(screen.getByRole('button', { name: 'Next period' }));
    expect(screen.getByTestId('where')).toHaveTextContent('?p=2026-03');
  });

  it('switches to a year that contains the month it was on', () => {
    renderAt('?p=2025-11');
    fireEvent.change(screen.getByLabelText('Period type'), { target: { value: 'year' } });
    expect(screen.getByTestId('where')).toHaveTextContent('?p=2025');
  });

  it('shows two date fields for a custom range', () => {
    renderAt('?p=2026-01-05..2026-02-10');
    expect(screen.getByLabelText('From')).toHaveValue('2026-01-05');
    expect(screen.getByLabelText('To')).toHaveValue('2026-02-10');
    expect(screen.queryByRole('button', { name: 'Next period' })).not.toBeInTheDocument();
  });

  it('does not let the period run into the future', () => {
    const today = new Date();
    const key = `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}`;
    renderAt(`?p=${key}`);
    expect(screen.getByRole('button', { name: 'Next period' })).toBeDisabled();
  });
});
