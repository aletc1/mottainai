import { ArrowDown, ArrowUp, Pencil, Plus } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router';
import { CardEditor } from '@/components/dashboard/card-editor';
import { ErrorNotice } from '@/components/error-notice';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import type { AmountTotal } from '@/hooks/data/classification';
import { useDashboardCardMutations, useDashboardCards, type CardRow, type DashboardCard } from '@/hooks/data/dashboard';
import { movementsLink, useDashboardFilters } from '@/hooks/use-dashboard-filters';
import { amountTone, formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

/** One amount cell: green above zero, red below, in the row's own currency. */
function Amount({ totals, currency }: { totals: AmountTotal[]; currency: string | null }) {
  const total = currency ? (totals.find((x) => x.currency === currency)?.total ?? 0) : null;
  return (
    <td className={`py-1.5 pl-3 text-right tabular-nums ${total === null ? '' : amountTone(total)}`}>
      {currency && total !== null ? formatMoney(total, currency) : '—'}
    </td>
  );
}

function CardView({
  card,
  first,
  last,
  onEdit,
  onMove
}: {
  card: DashboardCard;
  first: boolean;
  last: boolean;
  onEdit: () => void;
  onMove: (by: -1 | 1) => void;
}) {
  const t = useT().home.cards;
  const { period, holder } = useDashboardFilters();
  // A currency can appear only in the whole history (nothing booked in the period), so the table is the union.
  const currencies = [
    ...new Set([...card.totals, ...(card.showAllTime ? card.allTimeTotals : [])].map((x) => x.currency))
  ];
  const overlap = Math.max(card.overlapCount, card.showAllTime ? card.allTimeOverlapCount : 0);

  const linkOf = (row: CardRow) => {
    const extra: Record<string, string> = { status: 'Booked' };
    if (row.categoryId) extra.categoryId = row.categoryId;
    if (row.tagId) extra.tagId = row.tagId;
    if (row.sign !== 'net') extra.sign = row.sign;
    return movementsLink(period, holder, extra);
  };

  return (
    <Card>
      <CardHeader className="flex flex-row items-start justify-between gap-2">
        <CardTitle>{card.title}</CardTitle>
        <div className="flex shrink-0 items-center gap-0.5">
          <Button
            variant="ghost"
            size="icon"
            aria-label={t.moveUp(card.title)}
            disabled={first}
            onClick={() => onMove(-1)}
          >
            <ArrowUp />
          </Button>
          <Button
            variant="ghost"
            size="icon"
            aria-label={t.moveDown(card.title)}
            disabled={last}
            onClick={() => onMove(1)}
          >
            <ArrowDown />
          </Button>
          <Button variant="ghost" size="sm" aria-label={t.editCard(card.title)} onClick={onEdit}>
            <Pencil />
            {t.edit}
          </Button>
        </div>
      </CardHeader>
      <CardContent className="space-y-4">
        {(currencies.length > 0 ? currencies : [null]).map((currency) => (
          <div key={currency ?? 'none'} className="space-y-1.5">
            {currencies.length > 1 && <p className="text-sm font-medium">{currency}</p>}
            <table className="w-full text-sm">
              <caption className="sr-only">{t.caption(card.title)}</caption>
              <thead>
                <tr className="border-b text-xs text-muted-foreground">
                  <th scope="col" className="py-1.5 pr-3 text-left font-normal">
                    {t.concept}
                  </th>
                  <th scope="col" className="py-1.5 pl-3 text-right font-normal">
                    {t.period}
                  </th>
                  {card.showAllTime && (
                    <th scope="col" className="py-1.5 pl-3 text-right font-normal">
                      {t.allTime}
                    </th>
                  )}
                </tr>
              </thead>
              <tbody>
                {card.rows.map((row) => (
                  <tr key={row.id} className="border-b last:border-b-0">
                    <th scope="row" className="min-w-0 py-1.5 pr-3 text-left font-normal">
                      <Link to={linkOf(row)} className="hover:underline">
                        {row.label}
                        {row.sign !== 'net' && (
                          <span className="ml-1.5 text-xs text-muted-foreground">({t.sign[row.sign]})</span>
                        )}
                      </Link>
                    </th>
                    <Amount totals={row.totals} currency={currency} />
                    {card.showAllTime && <Amount totals={row.allTimeTotals} currency={currency} />}
                  </tr>
                ))}
              </tbody>
              {currency && card.rows.length > 1 && (
                <tfoot>
                  <tr className="border-t-2 font-medium">
                    <th scope="row" className="py-1.5 pr-3 text-left font-medium">
                      {t.total}
                    </th>
                    <Amount totals={card.totals} currency={currency} />
                    {card.showAllTime && <Amount totals={card.allTimeTotals} currency={currency} />}
                  </tr>
                </tfoot>
              )}
            </table>
          </div>
        ))}
        {currencies.length === 0 && <p className="text-xs text-muted-foreground">{t.noMovements}</p>}
        {overlap > 0 && <p className="text-xs text-muted-foreground">{t.overlap(overlap)}</p>}
      </CardContent>
    </Card>
  );
}

/** The family's own cards, for the period and holder in the address: what a person decided to follow, with a way to add, edit, reorder and delete them. */
export function CustomCards() {
  const t = useT().home.cards;
  const { api } = useDashboardFilters();
  const cards = useDashboardCards(api);
  const { reorder } = useDashboardCardMutations();
  const [editing, setEditing] = useState<DashboardCard | 'new' | null>(null);

  const list = cards.data?.cards ?? [];
  function move(index: number, by: -1 | 1) {
    const ids = list.map((c) => c.id);
    [ids[index], ids[index + by]] = [ids[index + by], ids[index]];
    reorder.mutate(ids);
  }

  return (
    <section className="space-y-3" aria-label={t.title}>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 className="text-lg font-medium">{t.title}</h3>
        <Button variant="outline" size="sm" onClick={() => setEditing('new')}>
          <Plus />
          {t.add}
        </Button>
      </div>
      <ErrorNotice error={cards.error ?? reorder.error} />
      {cards.isPending && <Skeleton className="h-24 w-full" />}
      {cards.data && list.length === 0 && <p className="text-sm text-muted-foreground">{t.empty}</p>}
      <div className="grid gap-4 lg:grid-cols-2">
        {list.map((card, index) => (
          <CardView
            key={card.id}
            card={card}
            first={index === 0}
            last={index === list.length - 1}
            onEdit={() => setEditing(card)}
            onMove={(by) => move(index, by)}
          />
        ))}
      </div>
      {editing && <CardEditor card={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
    </section>
  );
}
