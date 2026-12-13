import { X } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { TreeSelect } from '@/components/tree-select';
import { useChangeSetMutations } from '@/hooks/data/changeSets';
import { useRuleMutations } from '@/hooks/data/rules';
import { useTree } from '@/hooks/data/trees';
import { useTransaction, type Transaction } from '@/hooks/data/transactions';
import { formatDate, formatDateTime, formatMoney } from '@/lib/format';

function Row({ label, value }: { label: string; value: string | null | undefined }) {
  if (!value) return null;
  return (
    <div>
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className="text-sm break-words">{value}</dd>
    </div>
  );
}

const sourceLabel: Record<string, string> = {
  Manual: 'set by a person',
  Rule: 'set by a rule',
  Mcc: 'from the merchant category',
  System: 'from before the rules existed',
  AI: 'suggested'
};

/** The classification of one movement and its edit: a person's decision is applied at once, recorded, and locks the category and type against rules. */
function Classification({ t }: { t: Transaction }) {
  const navigate = useNavigate();
  const { data: categories } = useTree('categories');
  const { data: tags } = useTree('tags');
  const { classify } = useChangeSetMutations();
  const { fromTransaction } = useRuleMutations();
  const [categoryId, setCategoryId] = useState(t.categoryId ?? '');
  const [tagId, setTagId] = useState('');
  const editable = t.status === 'Booked' || t.status === 'Pending';

  return (
    <section className="space-y-3 border-t pt-4">
      <h3 className="text-sm font-medium">Classification</h3>
      <p className="text-sm">
        {t.categoryPath ?? 'Uncategorised'}
        {t.classificationSource && (
          <span className="text-muted-foreground">
            {' '}
            · {sourceLabel[t.classificationSource] ?? t.classificationSource}
          </span>
        )}
        {t.manualLocked && (
          <Badge className="ml-2" variant="secondary">
            Locked
          </Badge>
        )}
      </p>
      {t.tags.length > 0 && (
        <div className="flex flex-wrap gap-1">
          {t.tags.map((tag) => (
            <Button
              key={tag.id}
              variant="outline"
              size="xs"
              disabled={!editable || classify.isPending}
              title={`${tag.source} tag${editable ? ': click to remove' : ''}`}
              onClick={() => classify.mutate({ transactionId: t.id, change: { removeTags: [tag.id] } })}
            >
              {tag.path} {editable && '×'}
            </Button>
          ))}
        </div>
      )}
      {editable && (
        <>
          <div className="flex items-center gap-2">
            <div className="flex-1">
              <TreeSelect
                nodes={categories}
                value={categoryId}
                onChange={setCategoryId}
                emptyLabel="Choose a category…"
              />
            </div>
            <Button
              size="sm"
              disabled={!categoryId || categoryId === t.categoryId || classify.isPending}
              onClick={() => classify.mutate({ transactionId: t.id, change: { categoryId } })}
            >
              Set
            </Button>
          </div>
          <div className="flex items-center gap-2">
            <div className="flex-1">
              <TreeSelect
                nodes={tags}
                value={tagId}
                onChange={setTagId}
                emptyLabel="Add a tag…"
                exclude={new Set(t.tags.map((x) => x.id))}
              />
            </div>
            <Button
              size="sm"
              variant="outline"
              disabled={!tagId || classify.isPending}
              onClick={() =>
                classify.mutate(
                  { transactionId: t.id, change: { addTags: [tagId] } },
                  { onSuccess: () => setTagId('') }
                )
              }
            >
              Add
            </Button>
          </div>
          <div className="flex flex-wrap gap-2">
            {t.manualLocked && (
              <Button
                variant="ghost"
                size="sm"
                disabled={classify.isPending}
                onClick={() => classify.mutate({ transactionId: t.id, change: { resetToAutomatic: true } })}
              >
                Hand back to the rules
              </Button>
            )}
            <Button
              variant="ghost"
              size="sm"
              disabled={fromTransaction.isPending}
              onClick={() =>
                fromTransaction.mutate(t.id, { onSuccess: (draft) => navigate('/rules/new', { state: { draft } }) })
              }
            >
              Create a rule from this movement
            </Button>
          </div>
          <ErrorNotice error={classify.error ?? fromTransaction.error} />
        </>
      )}
    </section>
  );
}

/** The mapped fields of one movement. The bank's raw payload never leaves the server, so there is none to show. */
export function TransactionDrawer({ id, onClose }: { id: string; onClose: () => void }) {
  const { data, isPending, error } = useTransaction(id);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => event.key === 'Escape' && onClose();
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose]);

  const t = data?.transaction;

  return (
    <div className="fixed inset-0 z-50 flex justify-end bg-black/30" onClick={onClose}>
      <aside
        role="dialog"
        aria-label="Movement detail"
        className="h-full w-full max-w-md space-y-4 overflow-y-auto bg-background p-5 shadow-xl"
        onClick={(event) => event.stopPropagation()}
      >
        <div className="flex items-start justify-between gap-2">
          <h2 className="text-lg font-semibold">Movement</h2>
          <Button variant="ghost" size="icon" onClick={onClose} aria-label="Close">
            <X />
          </Button>
        </div>
        <ErrorNotice error={error} />
        {isPending && <Skeleton className="h-40 w-full" />}
        {data && t && (
          <>
            <p
              className={`text-2xl font-semibold ${t.amount < 0 ? 'text-destructive' : 'text-emerald-700 dark:text-emerald-400'}`}
            >
              {formatMoney(t.amount, t.currency)}
            </p>
            <div className="space-x-1">
              <Badge variant={t.status === 'Booked' ? 'default' : 'outline'}>{t.status}</Badge>
              {t.missingFromSource && <Badge variant="destructive">Review</Badge>}
            </div>
            {t.status === 'Superseded' && (
              <p className="text-sm text-muted-foreground">
                This pending movement was replaced by a booked one; the booked movement is the one that counts.
              </p>
            )}
            {t.status === 'Cancelled' && (
              <p className="text-sm text-muted-foreground">The bank never booked this pending movement.</p>
            )}
            {t.missingFromSource && (
              <p className="text-sm text-muted-foreground">
                The bank no longer reports this booked movement. It is kept and still counts: check it against the bank
                app (it may be a reversal).
              </p>
            )}
            <dl className="space-y-3">
              <Row label="Account" value={t.accountName} />
              <Row label="Booking date" value={formatDate(t.bookingDate)} />
              <Row label="Value date" value={formatDate(t.valueDate)} />
              <Row label="Counterparty" value={t.counterpartyName} />
              <Row label="Description" value={t.description} />
              <Row label="Type" value={data.movementType} />
              <Row label="Merchant category (MCC)" value={data.mcc} />
              <Row
                label="Bank transaction code"
                value={[data.bankTxCode, data.bankTxSubCode].filter(Boolean).join(' / ')}
              />
              <Row label="Bank reference" value={data.entryReference} />
              <Row label="Imported" value={formatDateTime(data.importedAt)} />
              <Row label="Last updated" value={formatDateTime(data.updatedAt)} />
            </dl>
            <Classification key={`${t.id}-${t.categoryId}-${t.tags.length}-${t.manualLocked}`} t={t} />
          </>
        )}
      </aside>
    </div>
  );
}
