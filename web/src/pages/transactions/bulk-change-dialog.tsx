import { useState } from 'react';
import { ChangeSetPanel } from '@/components/change-set-panel';
import { ErrorNotice } from '@/components/error-notice';
import { Modal } from '@/components/modal';
import { TreeSelect } from '@/components/tree-select';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { useChangeSetMutations, type ManualChange, type TransactionFilterBody } from '@/hooks/data/changeSets';
import { useTree } from '@/hooks/data/trees';
import { useT } from '@/lib/i18n/use-t';
import { movementTypes } from '@/pages/rules/rule-model';

const selectClass = 'h-8 w-full rounded-lg border bg-background px-2 text-sm';

/**
 * Sets a category, tags or a type for many movements: the chosen ones, or everything that matches the filter. It only proposes: the diff is shown first and nothing changes until
 * the person applies it.
 */
export function BulkChangeDialog({
  ids,
  filter,
  count,
  onClose
}: {
  ids?: string[];
  filter?: TransactionFilterBody;
  count: number;
  onClose: () => void;
}) {
  const t = useT();
  const b = t.transactions.bulk;
  const { data: categories } = useTree('categories');
  const { data: tags } = useTree('tags');
  const { reclassify } = useChangeSetMutations();
  const [categoryId, setCategoryId] = useState('');
  const [tagId, setTagId] = useState('');
  const [removeTagId, setRemoveTagId] = useState('');
  const [type, setType] = useState('');
  const [reset, setReset] = useState(false);
  const [draft, setDraft] = useState<string | null>(null);

  const change: ManualChange = {
    categoryId: categoryId || null,
    movementType: type || null,
    addTags: tagId ? [tagId] : [],
    removeTags: removeTagId ? [removeTagId] : [],
    resetToAutomatic: reset
  };
  const empty = !categoryId && !type && !tagId && !removeTagId && !reset;

  if (draft) {
    return (
      <Modal title={b.reviewTitle} onClose={onClose}>
        <ChangeSetPanel id={draft} onChanged={onClose} />
      </Modal>
    );
  }

  return (
    <Modal title={b.title(count)} onClose={onClose}>
      <form
        className="space-y-4"
        onSubmit={(event) => {
          event.preventDefault();
          reclassify.mutate(
            { transactionIds: ids, filter: ids ? undefined : filter, change },
            { onSuccess: (set) => setDraft(set.id) }
          );
        }}
      >
        <div className="grid gap-3 sm:grid-cols-2">
          <div className="space-y-1.5">
            <Label htmlFor="bulk-category">{b.setCategory}</Label>
            <TreeSelect
              id="bulk-category"
              nodes={categories}
              value={categoryId}
              onChange={setCategoryId}
              emptyLabel={b.leaveAsIs}
            />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="bulk-type">{b.setType}</Label>
            <select id="bulk-type" className={selectClass} value={type} onChange={(e) => setType(e.target.value)}>
              <option value="">{b.leaveAsIs}</option>
              {movementTypes.map((mt) => (
                <option key={mt} value={mt}>
                  {t.transactions.movementTypes[mt] ?? mt}
                </option>
              ))}
            </select>
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="bulk-tag">{b.addTag}</Label>
            <TreeSelect id="bulk-tag" nodes={tags} value={tagId} onChange={setTagId} emptyLabel={b.none} />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="bulk-untag">{b.removeTag}</Label>
            <TreeSelect
              id="bulk-untag"
              nodes={tags}
              value={removeTagId}
              onChange={setRemoveTagId}
              emptyLabel={b.none}
            />
          </div>
        </div>
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" checked={reset} onChange={(e) => setReset(e.target.checked)} />
          {b.handBack}
        </label>
        <p className="text-xs text-muted-foreground">{b.lockNote}</p>
        <ErrorNotice error={reclassify.error} />
        <div className="flex gap-2">
          <Button type="submit" disabled={empty || reclassify.isPending}>
            {b.review}
          </Button>
          <Button type="button" variant="outline" onClick={onClose}>
            {b.cancel}
          </Button>
        </div>
      </form>
    </Modal>
  );
}
