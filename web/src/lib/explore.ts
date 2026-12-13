import type { BreakdownNode } from '@/hooks/data/dashboard';

export type Direction = 'spend' | 'income';

export const UNCATEGORISED = 'uncategorised';

/** What a bar of the explorer stands for. `value` is positive in the direction asked; a refund category is negative (it reduces spending). */
export interface LevelItem {
  /** The key that goes in the address: a node id, or `uncategorised`. */
  key: string;
  name: string;
  color: string | null;
  value: number;
  count: number;
  hasChildren: boolean;
  kind: string;
  /** The movements that sit directly on a node that also has children. */
  own: boolean;
}

export interface BreakdownIndex {
  nodes: BreakdownNode[];
  byKey: Map<string, BreakdownNode>;
  children: Map<string | null, BreakdownNode[]>;
}

export const keyOf = (node: BreakdownNode): string =>
  node.kind === 'Uncategorised' ? UNCATEGORISED : (node.id as string);

/** The children of a node. The merged uncategorised part has none, and with no id of its own it must not be mistaken for the root level. */
function childrenOf(index: BreakdownIndex, node: BreakdownNode): BreakdownNode[] {
  return node.kind === 'Uncategorised' || node.id === null ? [] : (index.children.get(node.id) ?? []);
}

export function buildIndex(nodes: BreakdownNode[]): BreakdownIndex {
  const byKey = new Map(nodes.map((n) => [keyOf(n), n]));
  const children = new Map<string | null, BreakdownNode[]>();
  for (const node of nodes) {
    const list = children.get(node.parentId) ?? [];
    list.push(node);
    children.set(node.parentId, list);
  }
  return { nodes, byKey, children };
}

/** An address value to a node key: the family's own "uncategorised" node and the merged part are the same thing. */
export function resolveKey(index: BreakdownIndex, param: string | null): string | null {
  if (!param) return null;
  if (index.byKey.has(param)) return param;
  const merged = index.byKey.get(UNCATEGORISED);
  return merged && merged.id === param ? UNCATEGORISED : null;
}

/** The amount of a node in the direction asked, or null when it does not belong to that view (an income category in the spending view). */
export function valueOf(node: BreakdownNode, direction: Direction, own = false): number | null {
  const net = own ? node.ownNet : node.net;
  if (node.kind === 'Uncategorised') return direction === 'spend' ? -node.debits : node.credits;
  if (direction === 'income') return node.kind === 'Income' ? net : null;
  return node.kind === 'Expense' || node.kind === 'Refund' ? -net : null;
}

/** The bars of one level: the children of a node (the roots when none), plus what sits directly on it, biggest first. */
export function levelItems(index: BreakdownIndex, key: string | null, direction: Direction): LevelItem[] {
  const parent = key ? index.byKey.get(key) : null;
  const items: LevelItem[] = [];
  const toItem = (node: BreakdownNode, own: boolean): LevelItem | null => {
    const value = valueOf(node, direction, own);
    if (value === null || value === 0) return null;
    return {
      key: keyOf(node),
      name: node.name,
      color: node.color,
      value,
      count: own ? node.ownCount : node.count,
      hasChildren: !own && childrenOf(index, node).length > 0,
      kind: node.kind,
      own
    };
  };

  for (const child of parent ? childrenOf(index, parent) : (index.children.get(null) ?? [])) {
    const item = toItem(child, false);
    if (item) items.push(item);
  }
  if (parent && childrenOf(index, parent).length > 0) {
    const item = toItem(parent, true);
    if (item) items.push(item);
  }
  return items.sort((a, b) => b.value - a.value);
}

/** The root and each ancestor down to a node, for the breadcrumb. */
export function pathTo(index: BreakdownIndex, key: string | null): BreakdownNode[] {
  const path: BreakdownNode[] = [];
  for (
    let node = key ? index.byKey.get(key) : undefined;
    node;
    node = node.parentId ? index.byKey.get(node.parentId) : undefined
  ) {
    path.unshift(node);
  }
  return path;
}

export interface NatureTotals {
  fixed: number;
  essential: number;
  discretionary: number;
  variable: number;
  unassigned: number;
}

/** Spending in a subtree (the whole tree for null) by how avoidable the category it sits in is. Refunds and the uncategorised part have no nature. */
export function natureOfSubtree(index: BreakdownIndex, key: string | null): NatureTotals {
  const totals: NatureTotals = { fixed: 0, essential: 0, discretionary: 0, variable: 0, unassigned: 0 };
  const walk = (node: BreakdownNode) => {
    const own = valueOf(node, 'spend', true);
    if (own !== null) {
      if (node.nature === 'Fixed') totals.fixed += own;
      else if (node.nature === 'Essential') totals.essential += own;
      else if (node.nature === 'Discretionary') totals.discretionary += own;
      else if (node.nature === 'Variable') totals.variable += own;
      else totals.unassigned += own;
    }
    for (const child of childrenOf(index, node)) walk(child);
  };
  const start = key ? index.byKey.get(key) : null;
  if (start) walk(start);
  else for (const root of index.children.get(null) ?? []) walk(root);
  return totals;
}

/** The ids of a node and everything below it, for the movement list behind a bar. */
export function isLeaf(index: BreakdownIndex, key: string): boolean {
  const node = index.byKey.get(key);
  return !node || childrenOf(index, node).length === 0;
}
