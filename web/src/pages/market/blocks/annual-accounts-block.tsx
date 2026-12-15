import { useState } from 'react';

import { Button } from '@/components/ui/button';
import type { AnnualAccounts, AnnualYear } from '@/hooks/data/market';
import { formatDate } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { sourceLine } from '@/lib/market';
import { BlockCard } from '@/pages/market/blocks/block-card';

const SHARES = new Intl.NumberFormat('es-ES', { notation: 'compact', maximumFractionDigits: 2 });
const MONEY = new Intl.NumberFormat('es-ES', { notation: 'compact', maximumFractionDigits: 2 });
const PER_SHARE = new Intl.NumberFormat('es-ES', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

/** The last years the table opens with; "show all" gives up to the ten the sources keep. */
const RECENT_YEARS = 5;

type MoneyColumn = 'revenue' | 'grossProfit' | 'operatingIncome' | 'ebitda' | 'netIncome' | 'freeCashFlow' | 'netDebt';

const MONEY_COLUMNS: MoneyColumn[] = [
  'revenue',
  'grossProfit',
  'operatingIncome',
  'ebitda',
  'netIncome',
  'freeCashFlow',
  'netDebt'
];

/** A marker next to a figure the filing did not state as such; its title says how it was built. */
function Flagged({ flags, dictionary }: { flags: string[] | undefined; dictionary: Record<string, string> }) {
  if (!flags || flags.length === 0) return null;
  const title = flags.map((flag) => dictionary[flag] ?? flag).join('; ');

  return (
    <span title={title} aria-label={title} className="ml-0.5 cursor-help text-muted-foreground">
      †
    </span>
  );
}

/** A stock's annual accounts: the last fiscal years as a table (the numbers are the content), with where each year comes from and how it was converted. */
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
  const [showAll, setShowAll] = useState(false);
  const all = accounts?.years ?? [];
  const years = showAll ? all : all.slice(-RECENT_YEARS);
  const first = years[0];
  const last = years[years.length - 1];

  const money = (year: AnnualYear, column: MoneyColumn) => {
    const value = year[column];
    if (value === null || !accounts) return noData;
    return `${MONEY.format(value)} ${accounts.currency}`;
  };

  const sourceOf = (year: AnnualYear) => {
    const date = year.filedOn ? formatDate(year.filedOn) : null;
    if (year.source === 'sec') return m.sourceSec(year.form, date);
    if (year.source === 'esef') return m.sourceEsef(date, year.dateBasis === 'date-added');
    if (year.source === 'yahoo-fundamentals') return m.sourceYahoo;
    return m.sourceOther(year.source);
  };

  const labels: Record<MoneyColumn, string> = {
    revenue: m.colRevenue,
    grossProfit: m.colGrossProfit,
    operatingIncome: m.colOperatingIncome,
    ebitda: m.colEbitda,
    netIncome: m.colNetIncome,
    freeCashFlow: m.colFreeCashFlow,
    netDebt: m.colNetDebt
  };
  const anyFlag = years.some((year) => Object.keys(year.flags ?? {}).length > 0);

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
          <div
            role="region"
            aria-label={m.tableCaption(accounts.currency)}
            tabIndex={0}
            className="overflow-x-auto focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
          >
            <table className="w-full text-sm">
              <caption className="sr-only">{m.tableCaption(accounts.currency)}</caption>
              <thead>
                <tr className="border-b text-left text-muted-foreground">
                  <th scope="col" className="py-1.5 pr-3 font-medium">
                    {m.colYear}
                  </th>
                  <th scope="col" className="py-1.5 pr-3 font-medium whitespace-nowrap">
                    {m.colSource}
                  </th>
                  {MONEY_COLUMNS.slice(0, 6).map((column) => (
                    <th key={column} scope="col" className="py-1.5 pl-3 text-right font-medium">
                      {labels[column]}
                    </th>
                  ))}
                  <th scope="col" className="py-1.5 pl-3 text-right font-medium">
                    {m.colEps}
                  </th>
                  <th scope="col" className="py-1.5 pl-3 text-right font-medium">
                    {labels.netDebt}
                  </th>
                  <th scope="col" className="py-1.5 pl-3 text-right font-medium">
                    {m.colShares}
                  </th>
                </tr>
              </thead>
              <tbody>
                {years.map((year) => (
                  <tr key={year.fiscalYear} className="border-b last:border-0">
                    <th
                      scope="row"
                      className="py-1.5 pr-3 text-left font-normal"
                      title={m.yearEnd(formatDate(year.periodEnd))}
                    >
                      {year.fiscalYear}
                    </th>
                    <td className="py-1.5 pr-3 text-xs whitespace-nowrap text-muted-foreground">{sourceOf(year)}</td>
                    {MONEY_COLUMNS.slice(0, 6).map((column) => (
                      <td key={column} className="py-1.5 pl-3 text-right tabular-nums">
                        {money(year, column)}
                        <Flagged flags={year.flags?.[column]} dictionary={m.flags} />
                      </td>
                    ))}
                    <td className="py-1.5 pl-3 text-right tabular-nums">
                      {year.epsDiluted === null ? noData : `${PER_SHARE.format(year.epsDiluted)} ${accounts.currency}`}
                      <Flagged flags={year.flags?.epsDiluted} dictionary={m.flags} />
                    </td>
                    <td className="py-1.5 pl-3 text-right tabular-nums">
                      {money(year, 'netDebt')}
                      <Flagged flags={year.flags?.netDebt} dictionary={m.flags} />
                    </td>
                    <td className="py-1.5 pl-3 text-right tabular-nums">
                      {year.dilutedShares === null ? noData : SHARES.format(year.dilutedShares)}
                      <Flagged flags={year.flags?.dilutedShares} dictionary={m.flags} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {all.length > RECENT_YEARS && (
            <Button type="button" variant="outline" size="sm" onClick={() => setShowAll((v) => !v)}>
              {showAll ? m.showLess : m.showAll(all.length)}
            </Button>
          )}
          <ul className="space-y-1 text-xs text-muted-foreground">
            <li>
              {accounts.converted
                ? m.converted(accounts.accountsCurrency, accounts.currency)
                : m.ownCurrency(accounts.accountsCurrency)}
            </li>
            {years.some((year) => year.debtIncludesLeases) && <li>{m.leases}</li>}
            {anyFlag && <li>† {m.flagged}</li>}
            {accounts.personalUse && <li>{m.personalUse}</li>}
          </ul>
        </>
      )}
    </BlockCard>
  );
}
