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
import { formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { subtreeIds, useTree, useTreeMutations, type TreeKind, type TreeNode } from '@/hooks/data/trees';

type Action =
  | { type: 'create'; parent: TreeNode | null }
  | { type: 'rename'; node: TreeNode }
  | { type: 'move'; node: TreeNode }
  | { type: 'merge'; node: TreeNode }
  | { type: 'style'; node: TreeNode };

const routes: Record<TreeKind, string> = { categories: '/categories', tags: '/tags' };

/** Both trees on one screen: create, rename, move ("move to…"), merge, archive, and a link to each node's totals. */
export function TreesPage({ kind }: { kind: TreeKind }) {
  const [showArchived, setShowArchived] = useState(false);
  const { data: nodes, isPending, error } = useTree(kind, showArchived);
  const [action, setAction] = useState<Action | null>(null);
  const [collapsed, setCollapsed] = useState<Set<string>>(new Set());
  const mutations = useTreeMutations(kind);
  const t = useT().trees;
  const text = t[kind];
  const route = routes[kind];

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
          <Plus /> {text.newItem}
        </Button>
      </div>

      <label className="flex items-center gap-2 text-sm">
        <input type="checkbox" checked={showArchived} onChange={(e) => setShowArchived(e.target.checked)} />
        {t.list.showArchived}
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
                    aria-label={collapsed.has(n.id) ? t.list.expand : t.list.collapse}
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
                  to={`${route}/${n.id}`}
                  className={`font-medium hover:underline ${n.isActive ? '' : 'text-muted-foreground line-through'}`}
                >
                  {n.name}
                </Link>
                {kind === 'categories' && n.effectiveNature && (
                  <Badge variant="outline">
                    {t.nature[n.effectiveNature]}
                    {n.nature === null ? t.list.inherited : ''}
                  </Badge>
                )}
                {n.isProtected && <Badge variant="secondary">{t.list.builtIn}</Badge>}
                <span className="text-xs text-muted-foreground">{t.list.movementCount(n.transactionCount)}</span>
                {n.bookedTotals.length > 0 && (
                  <span className="text-xs font-medium tabular-nums" title={t.list.totalHint}>
                    {n.bookedTotals.map((x) => formatMoney(x.total, x.currency)).join(' · ')}
                  </span>
                )}
                <div className="ml-auto flex flex-wrap gap-1">
                  <Button variant="ghost" size="xs" onClick={() => setAction({ type: 'create', parent: n })}>
                    <Plus /> {t.list.addBelow}
                  </Button>
                  <Button variant="ghost" size="xs" onClick={() => setAction({ type: 'rename', node: n })}>
                    <Pencil /> {t.list.rename}
                  </Button>
                  {kind === 'categories' && (
                    <Button variant="ghost" size="xs" onClick={() => setAction({ type: 'style', node: n })}>
                      {t.list.style}
                    </Button>
                  )}
                  {!n.isProtected && (
                    <>
                      <Button variant="ghost" size="xs" onClick={() => setAction({ type: 'move', node: n })}>
                        <Move /> {t.list.moveTo}
                      </Button>
                      <Button variant="ghost" size="xs" onClick={() => setAction({ type: 'merge', node: n })}>
                        <GitMerge /> {t.list.mergeInto}
                      </Button>
                      <Button
                        variant="ghost"
                        size="xs"
                        disabled={mutations.archive.isPending}
                        onClick={() => mutations.archive.mutate({ id: n.id, archived: n.isActive })}
                      >
                        {n.isActive ? <Archive /> : <ArchiveRestore />}
                        {n.isActive ? t.list.archive : t.list.restore}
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
  const t = useT().trees;
  const text = t[kind];
  const d = t.dialog;
  const node = action.type === 'create' ? null : action.node;
  const [name, setName] = useState(action.type === 'rename' ? action.node.name : '');
  const [target, setTarget] = useState(action.type === 'move' ? (action.node.parentId ?? '') : '');
  const [nature, setNature] = useState(action.type === 'style' ? (action.node.nature ?? '') : '');
  const [color, setColor] = useState(action.type === 'style' ? (action.node.color ?? '') : '');
  const [mergedSet, setMergedSet] = useState<string | null>(null);
  const exclude = node ? subtreeIds(nodes, node.id) : undefined;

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
    create: action.type === 'create' && action.parent ? text.newBelow(action.parent.name) : text.newItem,
    rename: d.rename(node?.name ?? ''),
    move: d.move(node?.name ?? ''),
    merge: d.merge(node?.name ?? ''),
    style: d.style(node?.name ?? '')
  };

  if (mergedSet) {
    return (
      <Modal title={d.merged} onClose={onClose}>
        <p className="text-sm text-muted-foreground">{d.mergedBody}</p>
        <ChangeSetPanel id={mergedSet} />
      </Modal>
    );
  }

  return (
    <Modal title={titles[action.type]} onClose={onClose}>
      <form className="space-y-4" onSubmit={submit}>
        {(action.type === 'create' || action.type === 'rename') && (
          <div className="space-y-1.5">
            <Label htmlFor="node-name">{d.name}</Label>
            <Input id="node-name" value={name} maxLength={200} autoFocus onChange={(e) => setName(e.target.value)} />
            {action.type === 'create' && <p className="text-xs text-muted-foreground">{d.nameTip}</p>}
          </div>
        )}
        {action.type === 'move' && (
          <div className="space-y-1.5">
            <Label htmlFor="node-target">{d.newParent}</Label>
            <TreeSelect
              id="node-target"
              nodes={nodes}
              value={target}
              onChange={setTarget}
              emptyLabel={d.topLevel}
              exclude={exclude}
            />
            <p className="text-xs text-muted-foreground">{d.moveNote}</p>
          </div>
        )}
        {action.type === 'merge' && (
          <div className="space-y-1.5">
            <Label htmlFor="node-target">{d.mergeInto}</Label>
            <TreeSelect
              id="node-target"
              nodes={nodes}
              value={target}
              onChange={setTarget}
              emptyLabel={d.choose}
              exclude={exclude}
            />
            <p className="text-xs text-muted-foreground">{text.mergeNote}</p>
          </div>
        )}
        {action.type === 'style' && (
          <>
            <div className="space-y-1.5">
              <Label htmlFor="node-nature">{d.avoidable}</Label>
              <select
                id="node-nature"
                className="h-8 w-full rounded-lg border bg-background px-2 text-sm"
                value={nature}
                onChange={(e) => setNature(e.target.value)}
              >
                <option value="">{d.sameAsParent}</option>
                <option value="Fixed">{t.nature.Fixed}</option>
                <option value="Essential">{t.nature.Essential}</option>
                <option value="Discretionary">{t.nature.Discretionary}</option>
                <option value="Variable">{t.nature.Variable}</option>
              </select>
            </div>
            <div className="space-y-1.5">
              <Label htmlFor="node-color">{d.colour}</Label>
              <div className="flex items-center gap-2">
                <input
                  id="node-color"
                  type="color"
                  value={color || '#888888'}
                  onChange={(e) => setColor(e.target.value)}
                  className="h-8 w-12"
                />
                <Button type="button" variant="ghost" size="sm" onClick={() => setColor('')}>
                  {d.noColour}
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
            {action.type === 'merge' ? d.mergeAction : d.save}
          </Button>
          <Button type="button" variant="outline" onClick={onClose}>
            {d.cancel}
          </Button>
        </div>
      </form>
    </Modal>
  );
}
