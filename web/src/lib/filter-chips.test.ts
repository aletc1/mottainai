import { describe, expect, it } from 'vitest';
import { noFilters } from '@/hooks/data/transactions';
import type { Member } from '@/hooks/data/members';
import type { TreeNode } from '@/hooks/data/trees';
import { messages } from '@/lib/i18n/messages';
import { activeChips } from './filter-chips';

const node = (id: string, path: string) => ({ id, path }) as TreeNode;
const names = {
  categories: [node('c1', 'Housekeeping/Taxes')],
  tags: [node('t1', 'Social security')],
  members: [{ userId: 'u1', displayName: 'Ana', email: null, isCurrent: true } as Member]
};

describe('activeChips', () => {
  it('has none when nothing is filtered', () => {
    expect(activeChips(noFilters, names, messages.en)).toEqual([]);
  });

  it('says in words what a chart sent a person here to look at', () => {
    const chips = activeChips(
      { ...noFilters, categoryId: 'c1', from: '2026-03-01', to: '2026-03-31', status: 'Booked', holderId: 'u1' },
      names,
      messages.en
    );
    expect(chips.map((c) => c.label)).toEqual([
      'Category: Housekeeping/Taxes (and its subcategories)',
      'Holder: Me',
      'Period: 1/3/2026 – 31/3/2026',
      'Status: Booked'
    ]);
  });

  it('names the tag, the joint accounts and the uncategorised ones', () => {
    const labels = activeChips(
      { ...noFilters, tagId: 't1', joint: 'true', uncategorised: 'true', sign: 'debit', q: 'tgss' },
      names,
      messages.en
    ).map((c) => c.label);
    expect(labels).toEqual([
      'Uncategorised',
      'Tag: Social security (and its subtags)',
      'Joint accounts',
      'Money out',
      'Text: “tgss”'
    ]);
  });

  it('speaks Spanish when asked', () => {
    const labels = activeChips(
      { ...noFilters, categoryId: 'c1', status: 'Booked', holderId: 'u1', sign: 'credit', q: 'tgss' },
      names,
      messages.es
    ).map((c) => c.label);
    expect(labels).toEqual([
      'Categoría: Housekeeping/Taxes (y sus subcategorías)',
      'Titular: Yo',
      'Estado: Contabilizado',
      'Dinero que entra',
      'Texto: «tgss»'
    ]);
  });
});
