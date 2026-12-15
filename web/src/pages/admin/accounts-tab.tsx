import { ErrorNotice } from '@/components/error-notice';
import { Skeleton } from '@/components/ui/skeleton';
import { useMarketStatus, type FundamentalsCoverage } from '@/hooks/data/market-admin';
import { useT } from '@/lib/i18n/use-t';
import { sourceName } from '@/lib/market';
import { CompanyOverrides } from '@/pages/admin/company-overrides';
import { OfficialCoverageSection } from '@/pages/admin/official-coverage';
import { RunActions } from '@/pages/admin/run-actions';

function CoverageTable({ coverage }: { coverage: FundamentalsCoverage[] }) {
  const a = useT().market.admin;
  const sources = [...new Set(coverage.flatMap((row) => Object.keys(row.withFourYears)))].sort();
  const regions = useT().market.admin.regions as Record<string, string>;
  return (
    <div className="space-y-2">
      <h3 className="text-sm font-medium">{a.coverage.title}</h3>
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <caption className="sr-only">{a.coverage.caption}</caption>
          <thead>
            <tr className="border-b text-left text-muted-foreground">
              <th scope="col" className="py-1.5 pr-3 font-medium">
                {a.coverage.region}
              </th>
              {[
                a.coverage.stocks,
                a.coverage.withSymbol,
                a.coverage.withCap,
                a.coverage.inUniverse,
                a.coverage.withoutSector
              ].map((label) => (
                <th key={label} scope="col" className="py-1.5 pl-3 text-right font-medium">
                  {label}
                </th>
              ))}
              {sources.map((source) => (
                <th key={source} scope="col" className="py-1.5 pl-3 text-right font-medium">
                  {a.coverage.withYears(sourceName(source))}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {coverage.map((row) => (
              <tr key={row.region || 'none'} className="border-b last:border-0">
                <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                  {row.region ? (regions[row.region] ?? row.region) : a.coverage.noRegion}
                </th>
                {[row.stocks, row.withSymbol, row.withCap, row.inUniverse, row.withoutSector].map((value, index) => (
                  <td key={index} className="py-1.5 pl-3 text-right tabular-nums">
                    {value}
                  </td>
                ))}
                {sources.map((source) => (
                  <td key={source} className="py-1.5 pl-3 text-right tabular-nums">
                    {row.withFourYears[source] ?? 0}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

/** Company accounts: the runs that fetch them, how far they reach per region and source, and the corrections a person can make. */
export function AccountsTab() {
  const a = useT().market.admin;
  const status = useMarketStatus();
  const actions = [
    { kind: 'Fundamentals', label: a.refreshFundamentals },
    { kind: 'Sec', label: a.refreshSec },
    { kind: 'Esef', label: a.refreshEsef },
    { kind: 'Wikidata', label: a.refreshWikidata },
    { kind: 'Gleif', label: a.refreshIssuers }
  ];

  return (
    <>
      <RunActions actions={actions} />
      {status.isPending && <Skeleton className="h-20 w-full" />}
      <ErrorNotice error={status.error} />
      {status.data && status.data.coverage.length > 0 && <CoverageTable coverage={status.data.coverage} />}
      <OfficialCoverageSection />
      <CompanyOverrides />
    </>
  );
}
