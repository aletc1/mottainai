import type { AnnualAccounts, AnnualYear } from '@/hooks/data/market';
import { formatDate } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { sourceLine } from '@/lib/market';
import { BlockCard } from '@/pages/market/blocks/block-card';

const SHARES = new Intl.NumberFormat('es-ES', { notation: 'compact', maximumFractionDigits: 2 });
const MONEY = new Intl.NumberFormat('es-ES', { notation: 'compact', maximumFractionDigits: 2 });

type MoneyColumn = 'revenue' | 'operatingIncome' | 'netIncome' | 'freeCashFlow' | 'netDebt';

/** A figure the source did not give is "No data", never a zero. */
function money(year: AnnualYear, column: MoneyColumn, currency: string, noData: string): string {
  const value = year[column];
  if (value === null) return noData;
  const text = MONEY.format(value);
  return `${text} ${currency}`;
}

/** A stock's annual accounts: the last fiscal years as a table (the numbers are the content), with where they come from and how they were converted. */
export function AnnualAccountsBlock({
  accounts,
  personalUseOff
}: {
  accounts: AnnualAccounts | null;
  personalUseOff: boolean;
}) {
  const t = useT();
  const m = t.market.annualAccounts;
  const noData = t.market.page.noData;
  const first = accounts?.years[0];
  const last = accounts?.years[accounts.years.length - 1];

  return (
    <BlockCard
      title={m.title}
      info={m.info}
      sourceText={accounts ? sourceLine(accounts.source, accounts.fetchedAt, t) : undefined}
      empty={accounts ? undefined : personalUseOff ? m.emptyOff : m.empty}
    >
      {accounts && first && last && (
        <>
          <p className="text-sm text-muted-foreground">
            {m.summary(first.fiscalYear, last.fiscalYear, accounts.currency)}
          </p>
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <caption className="sr-only">{m.tableCaption(accounts.currency)}</caption>
              <thead>
                <tr className="border-b text-left text-muted-foreground">
                  <th scope="col" className="py-1.5 pr-3 font-medium">
                    {m.colYear}
                  </th>
                  {[
                    m.colRevenue,
                    m.colOperatingIncome,
                    m.colNetIncome,
                    m.colFreeCashFlow,
                    m.colNetDebt,
                    m.colShares
                  ].map((label) => (
                    <th key={label} scope="col" className="py-1.5 pl-3 text-right font-medium">
                      {label}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {accounts.years.map((year) => (
                  <tr key={year.fiscalYear} className="border-b last:border-0">
                    <th
                      scope="row"
                      className="py-1.5 pr-3 text-left font-normal"
                      title={m.yearEnd(formatDate(year.periodEnd))}
                    >
                      {year.fiscalYear}
                    </th>
                    {(['revenue', 'operatingIncome', 'netIncome', 'freeCashFlow', 'netDebt'] as const).map((column) => (
                      <td key={column} className="py-1.5 pl-3 text-right tabular-nums">
                        {money(year, column, accounts.currency, noData)}
                      </td>
                    ))}
                    <td className="py-1.5 pl-3 text-right tabular-nums">
                      {year.dilutedShares === null ? noData : SHARES.format(year.dilutedShares)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <ul className="space-y-1 text-xs text-muted-foreground">
            <li>
              {accounts.converted
                ? m.converted(accounts.accountsCurrency, accounts.currency)
                : m.ownCurrency(accounts.accountsCurrency)}
            </li>
            {last.debtIncludesLeases && <li>{m.leases}</li>}
            {accounts.personalUse && <li>{m.personalUse}</li>}
          </ul>
        </>
      )}
    </BlockCard>
  );
}
