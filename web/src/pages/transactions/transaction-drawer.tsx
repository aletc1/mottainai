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
import { useT } from '@/lib/i18n/use-t';

function Row({ label, value }: { label: string; value: string | null | undefined }) {
  if (!value) return null;
  return (
    <div>
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className="text-sm break-words">{value}</dd>
    </div>
  );
}

/** The classification of one movement and its edit: a person's decision is applied at once, recorded, and locks the category and type against rules. */
function Classification({ tx }: { tx: Transaction }) {
  const t = useT();
  const d = t.transactions.drawer;
  const navigate = useNavigate();
  const { data: categories } = useTree('categories');
  const { data: tags } = useTree('tags');
  const { classify } = useChangeSetMutations();
  const { fromTransaction } = useRuleMutations();
  const [categoryId, setCategoryId] = useState(tx.categoryId ?? '');
  const [tagId, setTagId] = useState('');
  const editable = tx.status === 'Booked' || tx.status === 'Pending';

  return (
    <section className="space-y-3 border-t pt-4">
      <h3 className="text-sm font-medium">{d.classification}</h3>
      <p className="text-sm">
        {tx.categoryPath ?? t.transactions.uncategorised}
        {tx.classificationSource && (
          <span className="text-muted-foreground">
            {' '}
            · {d.source[tx.classificationSource] ?? tx.classificationSource}
          </span>
        )}
        {tx.manualLocked && (
          <Badge className="ml-2" variant="secondary">
            {d.locked}
          </Badge>
        )}
      </p>
      {tx.tags.length > 0 && (
        <div className="flex flex-wrap gap-1">
          {tx.tags.map((tag) => (
            <Button
              key={tag.id}
              variant="outline"
              size="xs"
              disabled={!editable || classify.isPending}
              title={d.tagTitle(d.tagSource[tag.source] ?? tag.source, editable)}
              onClick={() => classify.mutate({ transactionId: tx.id, change: { removeTags: [tag.id] } })}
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
                emptyLabel={d.chooseCategory}
              />
            </div>
            <Button
              size="sm"
              disabled={!categoryId || categoryId === tx.categoryId || classify.isPending}
              onClick={() => classify.mutate({ transactionId: tx.id, change: { categoryId } })}
            >
              {d.set}
            </Button>
          </div>
          <div className="flex items-center gap-2">
            <div className="flex-1">
              <TreeSelect
                nodes={tags}
                value={tagId}
                onChange={setTagId}
                emptyLabel={d.addTagPlaceholder}
                exclude={new Set(tx.tags.map((x) => x.id))}
              />
            </div>
            <Button
              size="sm"
              variant="outline"
              disabled={!tagId || classify.isPending}
              onClick={() =>
                classify.mutate(
                  { transactionId: tx.id, change: { addTags: [tagId] } },
                  { onSuccess: () => setTagId('') }
                )
              }
            >
              {d.add}
            </Button>
          </div>
          <div className="flex flex-wrap gap-2">
            {tx.manualLocked && (
              <Button
                variant="ghost"
                size="sm"
                disabled={classify.isPending}
                onClick={() => classify.mutate({ transactionId: tx.id, change: { resetToAutomatic: true } })}
              >
                {d.handBackToRules}
              </Button>
            )}
            <Button
              variant="ghost"
              size="sm"
              disabled={fromTransaction.isPending}
              onClick={() =>
                fromTransaction.mutate(tx.id, { onSuccess: (draft) => navigate('/rules/new', { state: { draft } }) })
              }
            >
              {d.createRule}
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
  const t = useT();
  const d = t.transactions.drawer;
  const { data, isPending, error } = useTransaction(id);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => event.key === 'Escape' && onClose();
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose]);

  const tx = data?.transaction;

  return (
    <div className="fixed inset-0 z-50 flex justify-end bg-black/30" onClick={onClose}>
      <aside
        role="dialog"
        aria-label={d.label}
        className="h-full w-full max-w-md space-y-4 overflow-y-auto bg-background p-5 shadow-xl"
        onClick={(event) => event.stopPropagation()}
      >
        <div className="flex items-start justify-between gap-2">
          <h2 className="text-lg font-semibold">{d.title}</h2>
          <Button variant="ghost" size="icon" onClick={onClose} aria-label={d.close}>
            <X />
          </Button>
        </div>
        <ErrorNotice error={error} />
        {isPending && <Skeleton className="h-40 w-full" />}
        {data && tx && (
          <>
            <p
              className={`text-2xl font-semibold ${tx.amount < 0 ? 'text-destructive' : 'text-emerald-700 dark:text-emerald-400'}`}
            >
              {formatMoney(tx.amount, tx.currency)}
            </p>
            <div className="space-x-1">
              <Badge variant={tx.status === 'Booked' ? 'default' : 'outline'}>
                {t.transactions.status[tx.status] ?? tx.status}
              </Badge>
              {tx.missingFromSource && <Badge variant="destructive">{t.transactions.review}</Badge>}
              {tx.cardAccountId && <Badge variant="outline">{t.cards.billed}</Badge>}
            </div>
            {tx.cardAccountId && <p className="text-sm text-muted-foreground">{t.cards.billedTo(tx.cardName ?? '')}</p>}
            {tx.status === 'Superseded' && <p className="text-sm text-muted-foreground">{d.superseded}</p>}
            {tx.status === 'Cancelled' && <p className="text-sm text-muted-foreground">{d.cancelled}</p>}
            {tx.missingFromSource && <p className="text-sm text-muted-foreground">{d.missing}</p>}
            <dl className="space-y-3">
              <Row label={d.account} value={tx.accountName} />
              <Row label={d.bookingDate} value={formatDate(tx.bookingDate)} />
              <Row label={d.valueDate} value={formatDate(tx.valueDate)} />
              <Row label={d.counterparty} value={tx.counterpartyName} />
              <Row label={d.description} value={tx.description} />
              <Row
                label={d.type}
                value={
                  data.movementType
                    ? (t.transactions.movementTypes[data.movementType] ?? data.movementType)
                    : data.movementType
                }
              />
              <Row label={d.mcc} value={data.mcc} />
              <Row label={d.bankTxCode} value={[data.bankTxCode, data.bankTxSubCode].filter(Boolean).join(' / ')} />
              <Row label={d.bankReference} value={data.entryReference} />
              <Row label={d.imported} value={formatDateTime(data.importedAt)} />
              <Row label={d.updated} value={formatDateTime(data.updatedAt)} />
            </dl>
            <Classification key={`${tx.id}-${tx.categoryId}-${tx.tags.length}-${tx.manualLocked}`} tx={tx} />
          </>
        )}
      </aside>
    </div>
  );
}
