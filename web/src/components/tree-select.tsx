import type { TreeNode } from '@/hooks/data/trees';

const selectClass = 'h-8 w-full rounded-lg border bg-background px-2 text-sm';

/** The nodes in display order with their depth shown by indentation; archived ones and the `exclude`d ids are left out. */
export function TreeSelect({
  id,
  nodes,
  value,
  onChange,
  emptyLabel,
  exclude
}: {
  id?: string;
  nodes: TreeNode[] | undefined;
  value: string;
  onChange: (value: string) => void;
  emptyLabel: string;
  exclude?: ReadonlySet<string>;
}) {
  return (
    <select id={id} className={selectClass} value={value} onChange={(event) => onChange(event.target.value)}>
      <option value="">{emptyLabel}</option>
      {nodes
        ?.filter((n) => n.isActive && !exclude?.has(n.id))
        .map((n) => (
          <option key={n.id} value={n.id}>
            {'  '.repeat(Math.max(0, n.depth - 1))}
            {n.name}
          </option>
        ))}
    </select>
  );
}
