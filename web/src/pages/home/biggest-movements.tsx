import { useState } from 'react';
import { Badge } from '@/components/ui/badge';
import type { CurrencyBiggestMovements } from '@/hooks/data/dashboard';
import { formatDate, formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { cn } from '@/lib/utils';
import { TransactionDrawer } from '@/pages/transactions/transaction-drawer';

/**
 * The period's biggest movements, in or out, each with its category kind and tags. A row opens the movement. The description and the counterparty come from the bank
 * (or from whoever sent the payment): they are shown as plain text and nothing else.
 */
export function BiggestMovements({
  block,
  holderIsPerson
}: {
  block: CurrencyBiggestMovements;
  holderIsPerson: boolean;
}) {
  const t = useT().home.biggest;
  const [opened, setOpened] = useState<string | null>(null);
  if (block.items.length === 0) return <p className="text-sm text-muted-foreground">{t.none}</p>;

  return (
    <div className="space-y-3">
      <p className="text-sm text-muted-foreground">{t.subtitle}</p>
      <ul className="divide-y rounded-lg border">
        {block.items.map((item) => {
          const text = item.counterpartyName ?? item.description ?? t.noText;
          return (
            <li key={item.id}>
              <button
                type="button"
                onClick={() => setOpened(item.id)}
                aria-label={t.open(text)}
                className="flex w-full items-baseline justify-between gap-3 px-3 py-2.5 text-left text-sm hover:bg-muted/50 focus-visible:bg-muted/50"
              >
                <span className="min-w-0 space-y-1">
                  <span className="block truncate">{text}</span>
                  <span className="flex flex-wrap items-center gap-1.5 text-xs text-muted-foreground">
                    <span>{formatDate(item.bookingDate)}</span>
                    <Badge variant="secondary">{t.kinds[item.categoryKind] ?? item.categoryKind}</Badge>
                    <span>{item.categoryName ?? t.uncategorised}</span>
                    {item.tags.map((tag) => (
                      <Badge key={tag} variant="outline">
                        {tag}
                      </Badge>
                    ))}
                  </span>
                </span>
                <span className={cn('shrink-0 font-medium tabular-nums', item.amount < 0 && 'text-foreground')}>
                  {item.amount > 0 ? '+' : ''}
                  {formatMoney(item.amount, block.currency)}
                </span>
              </button>
            </li>
          );
        })}
      </ul>
      {holderIsPerson && <p className="text-xs text-muted-foreground">{t.share}</p>}
      {opened && <TransactionDrawer id={opened} onClose={() => setOpened(null)} />}
    </div>
  );
}
