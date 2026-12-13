import { describe, expect, it } from 'vitest';
import type { BankAccount } from '@/hooks/data/accounts';
import { messages } from '@/lib/i18n/messages';
import { connectionStatusText, groupByHolder, totalsByCurrency } from './accounts';

const account = (
  id: string,
  holders: { userId: string; name: string | null }[],
  balance: number | null,
  over: Partial<BankAccount> = {}
): BankAccount =>
  ({
    id,
    displayName: id,
    name: null,
    product: null,
    ibanMasked: null,
    currency: 'EUR',
    kind: 'Current',
    isActive: true,
    holders: holders.map((h) => ({ ...h, share: 1 / holders.length })),
    connectionId: 'c',
    bankName: 'Bank',
    connectionStatus: 'Active',
    connectionOwnerName: null,
    lastImportAt: null,
    balance:
      balance === null
        ? null
        : { type: 'CLBD', amount: balance, currency: 'EUR', referenceDate: null, fetchedAt: '2026-03-01T00:00:00Z' },
    balances: [],
    ...over
  }) as BankAccount;

const ana = { userId: 'a', name: 'Ana' };
const alex = { userId: 'x', name: 'Alex' };

describe('groupByHolder', () => {
  it('puts each person first, then the joint accounts, then the ones nobody holds', () => {
    const groups = groupByHolder(
      [
        account('j', [ana, alex], 1),
        account('n', [], 1),
        account('x1', [alex], 1),
        account('a1', [ana], 1),
        account('a2', [ana], 1)
      ],
      messages.en
    );
    expect(groups.map((g) => [g.label, g.accounts.length])).toEqual([
      ['Alex', 1],
      ['Ana', 2],
      ['Joint accounts', 1],
      ['No holder yet', 1]
    ]);
  });
});

describe('totalsByCurrency', () => {
  it('adds balances per currency and lets a card debt lower the total', () => {
    const totals = totalsByCurrency([
      account('a', [ana], 1000),
      account('b', [ana], 250.5),
      account('card', [ana], -100, { kind: 'Card' }),
      account('usd', [ana], 5, {
        balance: { type: 'CLBD', amount: 5, currency: 'USD', referenceDate: null, fetchedAt: '' }
      })
    ]);
    expect(totals).toEqual([
      { currency: 'EUR', total: 1150.5, accounts: 3 },
      { currency: 'USD', total: 5, accounts: 1 }
    ]);
  });

  it('leaves out inactive accounts and accounts with no balance yet', () => {
    expect(totalsByCurrency([account('off', [ana], 500, { isActive: false }), account('new', [ana], null)])).toEqual(
      []
    );
  });
});

describe('connectionStatusText', () => {
  it('says what a status means', () => {
    expect(connectionStatusText('ExpiringSoon', messages.en)).toBe('Access expires very soon');
    expect(connectionStatusText('Something', messages.en)).toBe('Something');
    expect(connectionStatusText('ExpiringSoon', messages.es)).toBe('El acceso caduca muy pronto');
  });
});
