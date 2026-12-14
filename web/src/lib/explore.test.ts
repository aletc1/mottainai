import { describe, expect, it } from 'vitest';
import type { BreakdownNode } from '@/hooks/data/dashboard';
import { buildIndex, isLeaf, levelItems, natureOfSubtree, pathTo, resolveKey, valueOf } from './explore';

const node = (over: Partial<BreakdownNode> & { id: string | null; name: string }): BreakdownNode => ({
  parentId: null,
  color: null,
  kind: 'Expense',
  nature: null,
  net: 0,
  ownNet: 0,
  count: 1,
  ownCount: 1,
  credits: 0,
  debits: 0,
  ...over
});

// Vivienda 900 = Alquiler 600 + Mantenimiento 250 + 50 directly; Ocio 120; Salario +3000; Reembolsos +30; Sin categorizar -40/+10
const nodes: BreakdownNode[] = [
  node({ id: 'viv', name: 'Vivienda', net: -900, ownNet: -50, nature: 'Fixed' }),
  node({ id: 'alq', name: 'Alquiler', parentId: 'viv', net: -600, ownNet: -600, nature: 'Fixed' }),
  node({ id: 'man', name: 'Mantenimiento', parentId: 'viv', net: -250, ownNet: -250, nature: 'Essential' }),
  node({ id: 'ocio', name: 'Ocio', net: -120, ownNet: -120, nature: 'Discretionary' }),
  node({ id: 'ing', name: 'Ingresos', kind: 'Income', net: 3000, ownNet: 3000 }),
  node({ id: 'rem', name: 'Reembolsos', kind: 'Refund', net: 30, ownNet: 30 }),
  node({ id: 'unc', name: 'Sin categorizar', kind: 'Uncategorised', net: -30, ownNet: -30, debits: -40, credits: 10 })
];
const index = buildIndex(nodes);

describe('valueOf', () => {
  it('reads spending positive, income positive and a refund negative', () => {
    expect(valueOf(nodes[0], 'spend')).toBe(900);
    expect(valueOf(nodes[4], 'income')).toBe(3000);
    expect(valueOf(nodes[5], 'spend')).toBe(-30);
  });

  it('leaves a category out of the view it does not belong to', () => {
    expect(valueOf(nodes[4], 'spend')).toBeNull();
    expect(valueOf(nodes[0], 'income')).toBeNull();
  });

  it('counts the uncategorised part by sign', () => {
    expect(valueOf(nodes[6], 'spend')).toBe(40);
    expect(valueOf(nodes[6], 'income')).toBe(10);
  });
});

describe('levelItems', () => {
  it('lists the roots of the spending view, biggest first, with the refund last', () => {
    expect(levelItems(index, null, 'spend').map((i) => [i.name, i.value])).toEqual([
      ['Vivienda', 900],
      ['Ocio', 120],
      ['Sin categorizar', 40],
      ['Reembolsos', -30]
    ]);
  });

  it('goes one level down and adds what sits directly on the node, so the parts add up', () => {
    const items = levelItems(index, 'viv', 'spend');
    expect(items.map((i) => [i.name, i.value, i.own])).toEqual([
      ['Alquiler', 600, false],
      ['Mantenimiento', 250, false],
      ['Vivienda', 50, true]
    ]);
    expect(items.reduce((sum, i) => sum + i.value, 0)).toBe(900);
  });

  it('has nothing below a leaf', () => {
    expect(levelItems(index, 'alq', 'spend')).toEqual([]);
    expect(isLeaf(index, 'alq')).toBe(true);
    expect(isLeaf(index, 'viv')).toBe(false);
  });

  it('lists the income roots in the income view', () => {
    expect(levelItems(index, null, 'income').map((i) => i.name)).toEqual(['Ingresos', 'Sin categorizar']);
  });
});

describe('a family with no "uncategorised" node of its own', () => {
  // The server sends the merged part with no id and no parent; it must not be taken for the root level.
  const bare = buildIndex([
    node({ id: 'viv', name: 'Vivienda', net: -900, ownNet: -900, nature: 'Fixed' }),
    node({ id: null, name: '', kind: 'Uncategorised', net: -40, ownNet: -40, debits: -40 })
  ]);

  it('has no children under the merged part, and so no endless walk', () => {
    expect(natureOfSubtree(bare, null)).toEqual({
      fixed: 900,
      essential: 0,
      discretionary: 0,
      variable: 0,
      unassigned: 40
    });
    expect(levelItems(bare, 'uncategorised', 'spend')).toEqual([]);
    expect(isLeaf(bare, 'uncategorised')).toBe(true);
    expect(levelItems(bare, null, 'spend').map((i) => [i.key, i.hasChildren])).toEqual([
      ['viv', false],
      ['uncategorised', false]
    ]);
  });
});

describe('pathTo and resolveKey', () => {
  it('walks up to the root', () => {
    expect(pathTo(index, 'alq').map((n) => n.name)).toEqual(['Vivienda', 'Alquiler']);
    expect(pathTo(index, null)).toEqual([]);
  });

  it("treats the family's own uncategorised node and the merged part as one", () => {
    const merged = buildIndex([node({ id: 'unc-id', name: 'Sin categorizar', kind: 'Uncategorised' })]);
    expect(resolveKey(merged, 'unc-id')).toBe('uncategorised');
    expect(resolveKey(merged, 'uncategorised')).toBe('uncategorised');
    expect(resolveKey(merged, 'something-else')).toBeNull();
  });
});

describe('natureOfSubtree', () => {
  it('splits spending by the nature of the category it sits in', () => {
    expect(natureOfSubtree(index, null)).toEqual({
      fixed: 650,
      essential: 250,
      discretionary: 120,
      variable: 0,
      unassigned: 40 - 30
    });
    expect(natureOfSubtree(index, 'viv')).toEqual({
      fixed: 650,
      essential: 250,
      discretionary: 0,
      variable: 0,
      unassigned: 0
    });
  });
});
