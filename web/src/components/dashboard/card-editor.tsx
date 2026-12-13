import { ArrowDown, ArrowUp, Plus, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Modal } from '@/components/modal';
import { TreeSelect } from '@/components/tree-select';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import {
  useDashboardCardMutations,
  type CardRowInput,
  type CardSign,
  type DashboardCard
} from '@/hooks/data/dashboard';
import { useTree } from '@/hooks/data/trees';
import { useT } from '@/lib/i18n/use-t';

const MAX_ROWS = 12;
const selectClass = 'h-8 w-full rounded-lg border bg-background px-2 text-sm';

interface RowState extends CardRowInput {
  key: string;
}

const newRow = (row?: Partial<CardRowInput>): RowState => ({
  key: crypto.randomUUID(),
  label: '',
  categoryId: null,
  tagId: null,
  sign: 'net',
  ...row
});

/** Creates or edits a card: a title and up to twelve rows, each a saved filter on a category and/or a tag. Saving replaces the rows; deleting asks twice and never touches a movement. */
export function CardEditor({ card, onClose }: { card: DashboardCard | null; onClose: () => void }) {
  const t = useT().home.cards.editor;
  const { data: categories } = useTree('categories');
  const { data: tags } = useTree('tags');
  const { create, update, remove } = useDashboardCardMutations();
  const [title, setTitle] = useState(card?.title ?? '');
  const [rows, setRows] = useState<RowState[]>(() =>
    card
      ? card.rows.map((r) => newRow({ label: r.label, categoryId: r.categoryId, tagId: r.tagId, sign: r.sign }))
      : [newRow()]
  );
  const [showAllTime, setShowAllTime] = useState(card?.showAllTime ?? true);
  const [confirming, setConfirming] = useState(false);

  const change = (key: string, patch: Partial<CardRowInput>) =>
    setRows((current) => current.map((r) => (r.key === key ? { ...r, ...patch } : r)));
  const move = (index: number, by: -1 | 1) =>
    setRows((current) => {
      const next = [...current];
      const target = index + by;
      if (target < 0 || target >= next.length) return current;
      [next[index], next[target]] = [next[target], next[index]];
      return next;
    });

  const valid =
    title.trim().length > 0 &&
    rows.length > 0 &&
    rows.every((r) => r.label.trim().length > 0 && (r.categoryId !== null || r.tagId !== null));
  const pending = create.isPending || update.isPending || remove.isPending;
  const error = create.error ?? update.error ?? remove.error;

  function save() {
    const body = {
      title: title.trim(),
      showAllTime,
      rows: rows.map((row) => ({
        label: row.label.trim(),
        categoryId: row.categoryId,
        tagId: row.tagId,
        sign: row.sign
      }))
    };
    if (card) update.mutate({ id: card.id, ...body }, { onSuccess: onClose });
    else create.mutate(body, { onSuccess: onClose });
  }

  return (
    <Modal title={card ? t.editTitle : t.newTitle} onClose={onClose}>
      <div className="space-y-4">
        <div className="space-y-1.5">
          <Label htmlFor="card-title">{t.title}</Label>
          <Input id="card-title" value={title} maxLength={60} onChange={(event) => setTitle(event.target.value)} />
        </div>
        <p className="text-sm text-muted-foreground">{t.hint}</p>
        <div className="flex items-start gap-2">
          <input
            id="card-all-time"
            type="checkbox"
            className="mt-1 size-4"
            checked={showAllTime}
            onChange={(event) => setShowAllTime(event.target.checked)}
          />
          <div>
            <Label htmlFor="card-all-time">{t.showAllTime}</Label>
            <p className="text-xs text-muted-foreground">{t.showAllTimeHint}</p>
          </div>
        </div>

        <fieldset className="space-y-3">
          <legend className="text-sm font-medium">{t.rows}</legend>
          {rows.map((row, index) => (
            <div key={row.key} className="grid gap-2 rounded-lg border p-3 sm:grid-cols-2">
              <div className="space-y-1.5 sm:col-span-2">
                <Label htmlFor={`row-${row.key}-label`}>{t.label}</Label>
                <Input
                  id={`row-${row.key}-label`}
                  value={row.label}
                  maxLength={40}
                  onChange={(event) => change(row.key, { label: event.target.value })}
                />
              </div>
              <div className="space-y-1.5">
                <Label htmlFor={`row-${row.key}-category`}>{t.category}</Label>
                <TreeSelect
                  id={`row-${row.key}-category`}
                  nodes={categories}
                  value={row.categoryId ?? ''}
                  onChange={(value) => change(row.key, { categoryId: value || null })}
                  emptyLabel={t.anyCategory}
                />
              </div>
              <div className="space-y-1.5">
                <Label htmlFor={`row-${row.key}-tag`}>{t.tag}</Label>
                <TreeSelect
                  id={`row-${row.key}-tag`}
                  nodes={tags}
                  value={row.tagId ?? ''}
                  onChange={(value) => change(row.key, { tagId: value || null })}
                  emptyLabel={t.anyTag}
                />
              </div>
              <div className="space-y-1.5">
                <Label htmlFor={`row-${row.key}-sign`}>{t.counts}</Label>
                <select
                  id={`row-${row.key}-sign`}
                  className={selectClass}
                  value={row.sign}
                  onChange={(event) => change(row.key, { sign: event.target.value as CardSign })}
                >
                  <option value="net">{t.net}</option>
                  <option value="debit">{t.debit}</option>
                  <option value="credit">{t.credit}</option>
                </select>
              </div>
              <div className="flex items-end justify-end gap-1">
                <Button
                  variant="ghost"
                  size="icon"
                  aria-label={t.rowUp(index + 1)}
                  disabled={index === 0}
                  onClick={() => move(index, -1)}
                >
                  <ArrowUp />
                </Button>
                <Button
                  variant="ghost"
                  size="icon"
                  aria-label={t.rowDown(index + 1)}
                  disabled={index === rows.length - 1}
                  onClick={() => move(index, 1)}
                >
                  <ArrowDown />
                </Button>
                <Button
                  variant="ghost"
                  size="icon"
                  aria-label={t.removeRow(index + 1)}
                  disabled={rows.length === 1}
                  onClick={() => setRows((current) => current.filter((r) => r.key !== row.key))}
                >
                  <Trash2 />
                </Button>
              </div>
            </div>
          ))}
          <Button
            variant="outline"
            size="sm"
            disabled={rows.length >= MAX_ROWS}
            onClick={() => setRows((r) => [...r, newRow()])}
          >
            <Plus />
            {t.addRow}
          </Button>
        </fieldset>

        {!valid && <p className="text-sm text-muted-foreground">{t.needNode}</p>}
        <ErrorNotice error={error} />

        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="flex flex-wrap items-center gap-2">
            <Button onClick={save} disabled={!valid || pending}>
              {pending ? t.saving : t.save}
            </Button>
            <Button variant="outline" onClick={onClose}>
              {t.cancel}
            </Button>
          </div>
          {card && (
            <div className="flex flex-wrap items-center gap-2">
              {confirming ? (
                <>
                  <span className="text-sm text-muted-foreground">{t.deleteNote}</span>
                  <Button
                    variant="destructive"
                    disabled={pending}
                    onClick={() => remove.mutate(card.id, { onSuccess: onClose })}
                  >
                    {t.confirmDelete}
                  </Button>
                </>
              ) : (
                <Button variant="ghost" onClick={() => setConfirming(true)}>
                  {t.delete}
                </Button>
              )}
            </div>
          )}
        </div>
      </div>
    </Modal>
  );
}
