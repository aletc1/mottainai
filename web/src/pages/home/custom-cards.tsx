import { ArrowDown, ArrowUp, Pencil, Plus } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router';
import { CardEditor } from '@/components/dashboard/card-editor';
import { ErrorNotice } from '@/components/error-notice';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useDashboardCardMutations, useDashboardCards, type CardRow, type DashboardCard } from '@/hooks/data/dashboard';
import { movementsLink, useDashboardFilters } from '@/hooks/use-dashboard-filters';
import { formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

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
  const currencies = card.totals.map((x) => x.currency);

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
      <CardContent className="space-y-3">
        {(currencies.length > 0 ? currencies : [null]).map((currency) => (
          <div key={currency ?? 'none'} className="space-y-1.5">
            {currencies.length > 1 && <p className="text-sm font-medium">{currency}</p>}
            <ul className="space-y-1.5 text-sm">
              {card.rows.map((row) => {
                const total = currency ? row.totals.find((x) => x.currency === currency) : undefined;
                return (
                  <li key={row.id} className="flex items-baseline justify-between gap-3">
                    <Link to={linkOf(row)} className="min-w-0 truncate hover:underline">
                      {row.label}
                      {row.sign !== 'net' && (
                        <span className="ml-1.5 text-xs text-muted-foreground">({t.sign[row.sign]})</span>
                      )}
                    </Link>
                    <span className="shrink-0 tabular-nums">
                      {currency ? formatMoney(total?.total ?? 0, currency) : '—'}
                    </span>
                  </li>
                );
              })}
            </ul>
            {currency && card.rows.length > 1 && (
              <p className="flex items-baseline justify-between gap-3 border-t pt-1.5 text-sm font-medium">
                <span>{t.total}</span>
                <span className="tabular-nums">
                  {formatMoney(card.totals.find((x) => x.currency === currency)?.total ?? 0, currency)}
                </span>
              </p>
            )}
          </div>
        ))}
        {currencies.length === 0 && <p className="text-xs text-muted-foreground">{t.noMovements}</p>}
        {card.overlapCount > 0 && <p className="text-xs text-muted-foreground">{t.overlap(card.overlapCount)}</p>}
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
