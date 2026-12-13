import { render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { describe, expect, it, vi } from 'vitest';
import type { BankAccount } from '@/hooks/data/accounts';
import type { BankConnection } from '@/hooks/data/banks';
import { ConnectionsCard } from './connections-card';

const connection = { id: 'c1', aspspName: 'Banco Uno', status: 'Active', lastSyncAt: null } as BankConnection;
const account = (over: Partial<BankAccount>): BankAccount =>
  ({
    id: 'a',
    displayName: 'Nómina',
    name: null,
    product: null,
    ibanMasked: 'ES12 **** 1234',
    currency: 'EUR',
    kind: 'Current',
    isActive: true,
    holders: [],
    connectionId: 'c1',
    bankName: 'Banco Uno',
    connectionStatus: 'Active',
    balance: { type: 'CLBD', amount: 1000, currency: 'EUR', referenceDate: null, fetchedAt: '' },
    balances: [],
    ...over
  }) as BankAccount;

const accounts = [
  account({ id: 'a1' }),
  account({
    id: 'a2',
    displayName: 'Visa',
    kind: 'Card',
    balance: { type: 'CLBD', amount: -250, currency: 'EUR', referenceDate: null, fetchedAt: '' }
  }),
  account({ id: 'a3', displayName: 'Vieja', isActive: false, balance: null })
];

vi.mock('@/hooks/data/banks', () => ({
  useBankConnections: () => ({ data: [connection], isPending: false, error: null })
}));
vi.mock('@/hooks/data/accounts', async (importActual) => ({
  ...(await importActual<typeof import('@/hooks/data/accounts')>()),
  useAccounts: () => ({ data: accounts })
}));

const plain = (text: string | null) => (text ?? '').replace(/\s/g, ' ');

describe('ConnectionsCard', () => {
  it('lists each bank with its accounts and the balance the bank reports', () => {
    render(
      <MemoryRouter>
        <ConnectionsCard />
      </MemoryRouter>
    );
    const nomina = screen.getByText('Nómina').closest('li') as HTMLElement;
    expect(within(nomina).getByText('1.000,00 €', { normalizer: plain })).toBeInTheDocument();
    const visa = screen.getByText('Visa').closest('li') as HTMLElement;
    expect(visa).toHaveTextContent('-250,00 €');
    expect(visa).toHaveTextContent(/owed/i);
    expect(screen.getByText('Vieja').closest('li')).toHaveTextContent(/inactive/i);
  });

  it('adds the active balances into one total per currency, cards that owe lowering it', () => {
    render(
      <MemoryRouter>
        <ConnectionsCard />
      </MemoryRouter>
    );
    expect(screen.getByText('Total in EUR')).toBeInTheDocument();
    expect(screen.getByText('750,00 €', { normalizer: plain })).toBeInTheDocument();
  });
});
