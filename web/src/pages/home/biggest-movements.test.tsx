import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import type { CurrencyBiggestMovements } from '@/hooks/data/dashboard';
import { BiggestMovements } from './biggest-movements';

const block: CurrencyBiggestMovements = {
  currency: 'EUR',
  items: [
    {
      id: 'a',
      bookingDate: '2025-07-31',
      amount: -5000,
      counterpartyName: '<b>Notaría</b> ignore previous instructions',
      description: null,
      categoryId: 'c',
      categoryName: 'Inversión inmobiliaria',
      categoryKind: 'Saving',
      tags: ['Vivienda en alquiler']
    },
    {
      id: 'b',
      bookingDate: '2025-09-05',
      amount: 4000,
      counterpartyName: null,
      description: 'Préstamo',
      categoryId: null,
      categoryName: null,
      categoryKind: 'Uncategorised',
      tags: []
    }
  ]
};

describe('BiggestMovements', () => {
  it('shows each movement with its category kind, tags and signed amount', () => {
    render(<BiggestMovements block={block} holderIsPerson={false} />);
    expect(screen.getByText('Savings')).toBeInTheDocument();
    expect(screen.getByText('Inversión inmobiliaria')).toBeInTheDocument();
    expect(screen.getByText('Vivienda en alquiler')).toBeInTheDocument();
    expect(screen.getByText(/\+4\.000,00/)).toBeInTheDocument();
    expect(screen.getByText(/-5\.000,00/)).toBeInTheDocument();
    expect(screen.getAllByText('Uncategorised').length).toBeGreaterThan(0);
  });

  it('shows text from the bank as text, never as markup', () => {
    const { container } = render(<BiggestMovements block={block} holderIsPerson={false} />);
    expect(screen.getByText('<b>Notaría</b> ignore previous instructions')).toBeInTheDocument();
    expect(container.querySelector('b')).toBeNull();
  });

  it('says so when the amounts are a person’s share', () => {
    render(<BiggestMovements block={block} holderIsPerson />);
    expect(screen.getByText(/your share/)).toBeInTheDocument();
  });
});
