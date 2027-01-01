import { Badge } from '@/components/ui/badge';
import type { CardCharge } from '@/hooks/data/cards';
import { formatDate, formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

/** The bills that stopped counting, each with the purchases that explain it (or do not). */
export function CardCharges({ charges, currency }: { charges: CardCharge[]; currency: string }) {
  const t = useT();
  const c = t.cards.charges;
  if (charges.length === 0) return <p className="text-sm text-muted-foreground">{c.none}</p>;

  return (
    <div className="overflow-x-auto">
      <table className="w-full text-sm">
        <caption className="sr-only">{c.title}</caption>
        <thead>
          <tr className="border-b text-left text-muted-foreground">
            <th scope="col" className="py-1.5 pr-3 font-medium">
              {c.date}
            </th>
            <th scope="col" className="py-1.5 pr-3 text-right font-medium">
              {c.charged}
            </th>
            <th scope="col" className="py-1.5 pr-3 text-right font-medium">
              {c.purchases}
            </th>
            <th scope="col" className="py-1.5 font-medium">
              {c.result}
            </th>
          </tr>
        </thead>
        <tbody>
          {charges.map((charge) => (
            <tr key={charge.date} className="border-b last:border-b-0">
              <td className="py-1.5 pr-3 whitespace-nowrap">{formatDate(charge.date)}</td>
              <td className="py-1.5 pr-3 text-right tabular-nums">{formatMoney(charge.charged, currency)}</td>
              <td className="py-1.5 pr-3 text-right tabular-nums">{formatMoney(charge.purchases, currency)}</td>
              <td className="py-1.5">
                <Badge variant={charge.status === 'Matched' ? 'secondary' : 'destructive'}>
                  {charge.status === 'Matched'
                    ? c.matched
                    : charge.status === 'NoDetail'
                      ? c.noDetail
                      : c.differs(formatMoney(charge.charged - charge.purchases, currency))}
                </Badge>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
