import { Archive, ArchiveRestore, ChevronRight, GitMerge, Move, Pencil, Plus } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router';
import { ChangeSetPanel } from '@/components/change-set-panel';
import { ErrorNotice } from '@/components/error-notice';
import { Modal } from '@/components/modal';
import { TreeSelect } from '@/components/tree-select';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Skeleton } from '@/components/ui/skeleton';
import { subtreeIds, useTree, useTreeMutations, type TreeKind, type TreeNode } from '@/hooks/data/trees';

type Action =
  | { type: 'create'; parent: TreeNode | null }
  | { type: 'rename'; node: TreeNode }
  | { type: 'move'; node: TreeNode }
  | { type: 'merge'; node: TreeNode }
  | { type: 'style'; node: TreeNode };

const natureLabel: Record<string, string> = { Fixed: 'Fixed', Essential: 'Essential', Discretionary: 'Discretionary' };

const copy: Record<TreeKind, { title: string; intro: string; single: string; route: string }> = {
  categories: {
    title: 'Categories',
    intro:
      'Every movement has one category, so totals never count it twice. A category can have as many levels below it as you need.',
    single: 'category',
    route: '/categories'
  },
  tags: {
    title: 'Tags',
    intro:
      'A movement can carry any number of tags, across categories (for example "Tax-deductible" or "Holidays 2026").',
    single: 'tag',
    route: '/tags'
  }
};

/** Both trees on one screen: create, rename, move ("move to…"), merge, archive, and a link to each node's totals. */
export function TreesPage({ kind }: { kind: TreeKind }) {
  const [showArchived, setShowArchived] = useState(false);
  const { data: nodes, isPending, error } = useTree(kind, showArchived);
  const [action, setAction] = useState<Action | null>(null);
  const [collapsed, setCollapsed] = useState<Set<string>>(new Set());
  const mutations = useTreeMutations(kind);
  const text = copy[kind];

  const visible = (nodes ?? []).filter((n) => {
    for (let parent = n.parentId; parent; parent = nodes?.find((x) => x.id === parent)?.parentId ?? null) {
      if (collapsed.has(parent)) return false;
    }
    return true;
  });

  function toggle(id: string) {
    setCollapsed((current) => {
      const next = new Set(current);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="space-y-1">
          <h1 className="text-2xl font-semibold tracking-tight">{text.title}</h1>
          <p className="max-w-2xl text-sm text-muted-foreground">{text.intro}</p>
        </div>
        <Button onClick={() => setAction({ type: 'create', parent: null })}>
          <Plus /> New {text.single}
        </Button>
      </div>

      <label className="flex items-center gap-2 text-sm">
        <input type="checkbox" checked={showArchived} onChange={(e) => setShowArchived(e.target.checked)} />
        Show archived
      </label>

      <ErrorNotice error={error ?? mutations.archive.error} />
      {isPending && <Skeleton className="h-48 w-full" />}
      {nodes && (
        <ul className="divide-y rounded-lg border">
          {visible.map((n) => {
            const hasChildren = nodes.some((x) => x.parentId === n.id);
            return (
              <li
                key={n.id}
                className="flex flex-wrap items-center gap-2 px-3 py-2"
                style={{ paddingLeft: `${0.75 + (n.depth - 1) * 1.25}rem` }}
              >
                {hasChildren ? (
                  <button
                    type="button"
                    aria-label={collapsed.has(n.id) ? 'Expand' : 'Collapse'}
                    onClick={() => toggle(n.id)}
                    className="text-muted-foreground"
                  >
                    <ChevronRight className={`size-4 transition-transform ${collapsed.has(n.id) ? '' : 'rotate-90'}`} />
                  </button>
                ) : (
                  <span className="size-4" />
                )}
                {n.color && (
                  <span
                    className="size-3 rounded-full border"
                    style={{ backgroundColor: n.color }}
                    aria-hidden="true"
                  />
                )}
                <Link
                  to={`${text.route}/${n.id}`}
                  className={`font-medium hover:underline ${n.isActive ? '' : 'text-muted-foreground line-through'}`}
                >
                  {n.name}
                </Link>
                {kind === 'categories' && n.effectiveNature && (
                  <Badge variant="outline">
                    {natureLabel[n.effectiveNature]}
                    {n.nature === null ? ' (inherited)' : ''}
                  </Badge>
                )}
                {n.isProtected && <Badge variant="secondary">Built in</Badge>}
                <span className="text-xs text-muted-foreground">{n.transactionCount} movements</span>
                <div className="ml-auto flex flex-wrap gap-1">
                  <Button variant="ghost" size="xs" onClick={() => setAction({ type: 'create', parent: n })}>
                    <Plus /> Add below
                  </Button>
                  <Button variant="ghost" size="xs" onClick={() => setAction({ type: 'rename', node: n })}>
                    <Pencil /> Rename
                  </Button>
                  {kind === 'categories' && (
                    <Button variant="ghost" size="xs" onClick={() => setAction({ type: 'style', node: n })}>
                      Style
                    </Button>
                  )}
                  {!n.isProtected && (
                    <>
                      <Button variant="ghost" size="xs" onClick={() => setAction({ type: 'move', node: n })}>
                        <Move /> Move to…
                      </Button>
                      <Button variant="ghost" size="xs" onClick={() => setAction({ type: 'merge', node: n })}>
                        <GitMerge /> Merge into…
                      </Button>
                      <Button
                        variant="ghost"
                        size="xs"
                        disabled={mutations.archive.isPending}
                        onClick={() => mutations.archive.mutate({ id: n.id, archived: n.isActive })}
                      >
                        {n.isActive ? <Archive /> : <ArchiveRestore />}
                        {n.isActive ? 'Archive' : 'Restore'}
                      </Button>
                    </>
                  )}
                </div>
              </li>
            );
          })}
        </ul>
      )}

      {action && nodes && <NodeDialog kind={kind} action={action} nodes={nodes} onClose={() => setAction(null)} />}
    </div>
  );
}

function NodeDialog({
  kind,
  action,
  nodes,
  onClose
}: {
  kind: TreeKind;
  action: Action;
  nodes: TreeNode[];
  onClose: () => void;
}) {
  const mutations = useTreeMutations(kind);
  const node = action.type === 'create' ? null : action.node;
  const [name, setName] = useState(action.type === 'rename' ? action.node.name : '');
  const [target, setTarget] = useState(action.type === 'move' ? (action.node.parentId ?? '') : '');
  const [nature, setNature] = useState(action.type === 'style' ? (action.node.nature ?? '') : '');
  const [color, setColor] = useState(action.type === 'style' ? (action.node.color ?? '') : '');
  const [mergedSet, setMergedSet] = useState<string | null>(null);
  const exclude = node ? subtreeIds(nodes, node.id) : undefined;
  const single = copy[kind].single;

  const failure =
    mutations.create.error ??
    mutations.rename.error ??
    mutations.move.error ??
    mutations.merge.error ??
    mutations.style.error;

  function submit(event: React.FormEvent) {
    event.preventDefault();
    if (action.type === 'create') {
      // A path like "Housekeeping/Taxes" creates the missing levels as well.
      const body = name.includes('/')
        ? { path: name, parentId: action.parent?.id ?? null }
        : { name, parentId: action.parent?.id ?? null };
      mutations.create.mutate(body, { onSuccess: onClose });
    } else if (action.type === 'rename') {
      mutations.rename.mutate({ id: action.node.id, name }, { onSuccess: onClose });
    } else if (action.type === 'move') {
      mutations.move.mutate({ id: action.node.id, parentId: target || null }, { onSuccess: onClose });
    } else if (action.type === 'merge') {
      mutations.merge.mutate(
        { id: action.node.id, targetId: target },
        { onSuccess: (result) => (result.changeSetId ? setMergedSet(result.changeSetId) : onClose()) }
      );
    } else {
      mutations.style.mutate(
        { id: action.node.id, color: color || null, nature: nature || null, inheritNature: nature === '' },
        { onSuccess: onClose }
      );
    }
  }

  const titles: Record<Action['type'], string> = {
    create: action.type === 'create' && action.parent ? `New ${single} below ${action.parent.name}` : `New ${single}`,
    rename: `Rename ${node?.name}`,
    move: `Move ${node?.name} to…`,
    merge: `Merge ${node?.name} into…`,
    style: `Style of ${node?.name}`
  };

  if (mergedSet) {
    return (
      <Modal title="Merged" onClose={onClose}>
        <p className="text-sm text-muted-foreground">The movements were moved. This is what changed:</p>
        <ChangeSetPanel id={mergedSet} />
      </Modal>
    );
  }

  return (
    <Modal title={titles[action.type]} onClose={onClose}>
      <form className="space-y-4" onSubmit={submit}>
        {(action.type === 'create' || action.type === 'rename') && (
          <div className="space-y-1.5">
            <Label htmlFor="node-name">Name</Label>
            <Input id="node-name" value={name} maxLength={200} autoFocus onChange={(e) => setName(e.target.value)} />
            {action.type === 'create' && (
              <p className="text-xs text-muted-foreground">
                Tip: "Housekeeping/Taxes" creates both levels if they do not exist.
              </p>
            )}
          </div>
        )}
        {action.type === 'move' && (
          <div className="space-y-1.5">
            <Label htmlFor="node-target">New parent</Label>
            <TreeSelect
              id="node-target"
              nodes={nodes}
              value={target}
              onChange={setTarget}
              emptyLabel="(top level)"
              exclude={exclude}
            />
            <p className="text-xs text-muted-foreground">Everything below it moves along.</p>
          </div>
        )}
        {action.type === 'merge' && (
          <div className="space-y-1.5">
            <Label htmlFor="node-target">Merge into</Label>
            <TreeSelect
              id="node-target"
              nodes={nodes}
              value={target}
              onChange={setTarget}
              emptyLabel="Choose…"
              exclude={exclude}
            />
            <p className="text-xs text-muted-foreground">
              Its movements, children and rules move to the {single} you choose, and this one is archived. A merge
              cannot be undone as a whole.
            </p>
          </div>
        )}
        {action.type === 'style' && (
          <>
            <div className="space-y-1.5">
              <Label htmlFor="node-nature">How avoidable is it?</Label>
              <select
                id="node-nature"
                className="h-8 w-full rounded-lg border bg-background px-2 text-sm"
                value={nature}
                onChange={(e) => setNature(e.target.value)}
              >
                <option value="">Same as the parent</option>
                <option value="Fixed">Fixed</option>
                <option value="Essential">Essential</option>
                <option value="Discretionary">Discretionary</option>
              </select>
            </div>
            <div className="space-y-1.5">
              <Label htmlFor="node-color">Colour</Label>
              <div className="flex items-center gap-2">
                <input
                  id="node-color"
                  type="color"
                  value={color || '#888888'}
                  onChange={(e) => setColor(e.target.value)}
                  className="h-8 w-12"
                />
                <Button type="button" variant="ghost" size="sm" onClick={() => setColor('')}>
                  No colour
                </Button>
              </div>
            </div>
          </>
        )}
        <ErrorNotice error={failure} />
        <div className="flex gap-2">
          <Button
            type="submit"
            disabled={
              (action.type !== 'style' && action.type !== 'move' && name.trim() === '' && action.type !== 'merge') ||
              (action.type === 'merge' && !target)
            }
          >
            {action.type === 'merge' ? 'Merge' : 'Save'}
          </Button>
          <Button type="button" variant="outline" onClick={onClose}>
            Cancel
          </Button>
        </div>
      </form>
    </Modal>
  );
}
