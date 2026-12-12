import { X } from 'lucide-react';
import { useEffect } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { useTransaction } from '@/hooks/data/transactions';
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
            <p className="text-2xl font-semibold">{formatMoney(t.amount, t.currency)}</p>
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
          </>
        )}
      </aside>
    </div>
  );
}
