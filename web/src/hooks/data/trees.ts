import { useQueryClient } from '@tanstack/react-query';
import { useApiMutation, useGet } from '@/hooks/core';
import { apiRequest } from '@/lib/api';

/** The two trees share one API shape: `categories` (one per movement) and `tags` (any number per movement). */
export type TreeKind = 'categories' | 'tags';

export interface TreeNode {
  id: string;
  parentId: string | null;
  name: string;
  /** The names from the root down, joined with `/`. */
  path: string;
  depth: number;
  key: string | null;
  kind: string | null;
  /** The node's own nature, or null when it inherits its parent's. */
  nature: 'Fixed' | 'Essential' | 'Discretionary' | 'Variable' | null;
  effectiveNature: 'Fixed' | 'Essential' | 'Discretionary' | 'Variable' | null;
  color: string | null;
  isActive: boolean;
  isProtected: boolean;
  transactionCount: number;
  /** Booked movements directly on the node (not its subtree), one signed total per currency. */
  bookedTotals: { currency: string; total: number; count: number }[];
}

export interface MergeResult {
  changeSetId: string | null;
  movements: number;
  children: number;
  rules: number;
}

export const treeKey = (kind: TreeKind) => [kind] as const;

export function useTree(kind: TreeKind, includeArchived = false) {
  return useGet<TreeNode[]>([kind, { includeArchived }], `/api/${kind}?archived=${includeArchived}`);
}

/** A tree changes what every classification screen shows, so any tree edit refreshes all of them. */
export function useTreeMutations(kind: TreeKind) {
  const queryClient = useQueryClient();
  const refresh = () => queryClient.invalidateQueries();
  const base = `/api/${kind}`;
  return {
    create: useApiMutation(
      (body: {
        parentId?: string | null;
        name?: string;
        path?: string;
        nature?: string | null;
        color?: string | null;
      }) => apiRequest<{ id: string; path: string; created: boolean }>('POST', base, { body }),
      refresh
    ),
    rename: useApiMutation(
      ({ id, name }: { id: string; name: string }) =>
        apiRequest<void>('POST', `${base}/${encodeURIComponent(id)}/rename`, { body: { name } }),
      refresh
    ),
    move: useApiMutation(
      ({ id, parentId }: { id: string; parentId: string | null }) =>
        apiRequest<void>('POST', `${base}/${encodeURIComponent(id)}/move`, { body: { parentId } }),
      refresh
    ),
    archive: useApiMutation(
      ({ id, archived }: { id: string; archived: boolean }) =>
        apiRequest<void>('POST', `${base}/${encodeURIComponent(id)}/${archived ? 'archive' : 'unarchive'}`),
      refresh
    ),
    merge: useApiMutation(
      ({ id, targetId }: { id: string; targetId: string }) =>
        apiRequest<MergeResult>('POST', `${base}/${encodeURIComponent(id)}/merge`, { body: { targetId } }),
      refresh
    ),
    style: useApiMutation(
      ({ id, ...body }: { id: string; color: string | null; nature: string | null; inheritNature: boolean }) =>
        apiRequest<void>('PUT', `${base}/${encodeURIComponent(id)}/style`, { body }),
      refresh
    )
  };
}

/** The ids of a node and everything below it, from the tree already loaded. */
export function subtreeIds(nodes: TreeNode[], id: string): Set<string> {
  const ids = new Set<string>([id]);
  let grew = true;
  while (grew) {
    grew = false;
    for (const n of nodes) {
      if (n.parentId && ids.has(n.parentId) && !ids.has(n.id)) {
        ids.add(n.id);
        grew = true;
      }
    }
  }
  return ids;
}
