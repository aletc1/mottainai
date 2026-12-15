import { ErrorNotice } from '@/components/error-notice';
import { Skeleton } from '@/components/ui/skeleton';
import { useOfficialCoverage, type OfficialCoverage } from '@/hooks/data/market-admin';
import { formatDate } from '@/lib/format';
import { getLanguage } from '@/lib/i18n/language';
import { useT } from '@/lib/i18n/use-t';
import { sourceName } from '@/lib/market';

const SIZE = new Intl.NumberFormat('es-ES', { notation: 'compact', maximumFractionDigits: 1 });
const PERCENT = new Intl.NumberFormat('es-ES', { style: 'percent', maximumFractionDigits: 1 });

function Progress({ coverage }: { coverage: OfficialCoverage }) {
  const o = useT().market.admin.official;
  return (
    <ul className="space-y-0.5 text-xs text-muted-foreground">
      {coverage.progress.map((p) => (
        <li key={p.source}>
          {p.source === 'esef'
            ? o.progressEsef(sourceName(p.source), p.indexCursorAt ? formatDate(p.indexCursorAt) : o.never)
            : o.progress(
                sourceName(p.source),
                p.bulkInProgress ? o.progressRunning : p.bulkReadAt ? formatDate(p.bulkReadAt) : o.never,
                p.indexThrough ? formatDate(p.indexThrough) : o.never
              )}
        </li>
      ))}
    </ul>
  );
}

function Coverage({ coverage }: { coverage: OfficialCoverage }) {
  const o = useT().market.admin.official;
  const regions = useT().market.admin.regions as Record<string, string>;
  const figures = [...new Set(coverage.rows.flatMap((row) => Object.keys(row.latestYearFigures)))].filter((figure) =>
    coverage.rows.some((row) => (row.latestYearFigures[figure] ?? 0) > 0)
  );
  const heads = [o.companies, o.linked, o.pendingIfrs, o.years(4), o.years(5), o.years(10)];

  return (
    <div className="space-y-4">
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <caption className="sr-only">{o.caption}</caption>
          <thead>
            <tr className="border-b text-left text-muted-foreground">
              <th scope="col" className="py-1.5 pr-3 font-medium">
                {o.source}
              </th>
              <th scope="col" className="py-1.5 pr-3 font-medium">
                {o.region}
              </th>
              {heads.map((label) => (
                <th key={label} scope="col" className="py-1.5 pl-3 text-right font-medium">
                  {label}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {coverage.rows.map((row) => (
              <tr key={`${row.source}-${row.region}`} className="border-b last:border-0">
                <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                  {sourceName(row.source)}
                </th>
                <td className="py-1.5 pr-3">{row.region ? (regions[row.region] ?? row.region) : '—'}</td>
                {[row.companies, row.linked, row.pendingIfrs, row.fourYears, row.fiveYears, row.tenYears].map(
                  (value, index) => (
                    <td key={index} className="py-1.5 pl-3 text-right tabular-nums">
                      {value}
                    </td>
                  )
                )}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {figures.length > 0 && (
        <div className="space-y-1">
          <h4 className="text-sm font-medium">{o.figuresTitle}</h4>
          <div className="max-h-72 overflow-auto">
            <table className="w-full text-sm">
              <thead className="sticky top-0 bg-background">
                <tr className="border-b text-left text-muted-foreground">
                  <th scope="col" className="py-1.5 pr-3 font-medium">
                    {o.figureHeader}
                  </th>
                  {coverage.rows.map((row) => (
                    <th key={`${row.source}-${row.region}`} scope="col" className="py-1.5 pl-3 text-right font-medium">
                      {sourceName(row.source)} {row.region ? (regions[row.region] ?? row.region) : ''}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {figures.map((figure) => (
                  <tr key={figure} className="border-b last:border-0">
                    <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                      {o.figures[figure] ?? figure}
                    </th>
                    {coverage.rows.map((row) => (
                      <td key={`${row.source}-${row.region}`} className="py-1.5 pl-3 text-right tabular-nums">
                        {row.latestYearFigures[figure] ?? 0}
                      </td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
}

function Countries({ coverage }: { coverage: OfficialCoverage }) {
  const o = useT().market.admin.official;
  if (coverage.countries.length === 0) return null;
  const names = new Intl.DisplayNames([getLanguage()], { type: 'region' });
  const name = (code: string) => {
    try {
      return code ? names.of(code) : '—';
    } catch {
      return code;
    }
  };

  return (
    <div className="space-y-1">
      <h4 className="text-sm font-medium">{o.countriesTitle}</h4>
      <p className="text-xs text-muted-foreground">{o.countriesNote}</p>
      <div className="max-h-80 overflow-auto">
        <table className="w-full text-sm">
          <caption className="sr-only">{o.countriesCaption}</caption>
          <thead className="sticky top-0 bg-background">
            <tr className="border-b text-left text-muted-foreground">
              <th scope="col" className="py-1.5 pr-3 font-medium">
                {o.country}
              </th>
              {[o.countryStocks, o.countryLinked, o.countryWithYears, o.countryWithFourYears, o.countryYahooOnly].map(
                (label) => (
                  <th key={label} scope="col" className="py-1.5 pl-3 text-right font-medium">
                    {label}
                  </th>
                )
              )}
            </tr>
          </thead>
          <tbody>
            {coverage.countries.map((row) => (
              <tr key={row.country || 'none'} className="border-b last:border-0">
                <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                  {name(row.country)}
                  {row.notOnRegister && (
                    <span className="ml-2 text-xs text-muted-foreground">({o.countryNotOnRegister})</span>
                  )}
                </th>
                {[row.stocks, row.linked, row.withOfficialYears, row.withFourOfficialYears, row.yahooOnly].map(
                  (value, index) => (
                    <td key={index} className="py-1.5 pl-3 text-right tabular-nums">
                      {value}
                    </td>
                  )
                )}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

function Unlinked({ coverage }: { coverage: OfficialCoverage }) {
  const o = useT().market.admin.official;
  const regions = useT().market.admin.regions as Record<string, string>;
  if (coverage.unlinked.length === 0) return null;
  const basis = (value: string | null) =>
    value === 'public-float' ? o.basisPublicFloat : value === 'revenue' ? o.basisRevenue : (value ?? '');

  return (
    <div className="space-y-1">
      <h4 className="text-sm font-medium">{o.unlinkedTitle}</h4>
      <p className="text-xs text-muted-foreground">{o.unlinkedNote}</p>
      <div className="max-h-80 overflow-auto">
        <table className="w-full text-sm">
          <caption className="sr-only">{o.unlinkedCaption}</caption>
          <thead className="sticky top-0 bg-background">
            <tr className="border-b text-left text-muted-foreground">
              {[o.name, o.identifier, o.region, o.basis].map((label) => (
                <th key={label} scope="col" className="py-1.5 pr-3 font-medium">
                  {label}
                </th>
              ))}
              <th scope="col" className="py-1.5 pl-3 text-right font-medium">
                {o.size}
              </th>
            </tr>
          </thead>
          <tbody>
            {coverage.unlinked.map((company) => (
              <tr key={`${company.source}-${company.identifier}`} className="border-b last:border-0">
                <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                  {company.name}
                </th>
                <td className="py-1.5 pr-3 tabular-nums">{company.identifier}</td>
                <td className="py-1.5 pr-3">{company.region ? (regions[company.region] ?? company.region) : '—'}</td>
                <td className="py-1.5 pr-3">{basis(company.sizeBasis)}</td>
                <td className="py-1.5 pl-3 text-right tabular-nums">
                  {company.sizeEur === null ? '—' : SIZE.format(company.sizeEur)}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

function Comparison({ coverage }: { coverage: OfficialCoverage }) {
  const o = useT().market.admin.official;
  const { comparison } = coverage;
  if (comparison.figures.length === 0) {
    return (
      <div className="space-y-1">
        <h4 className="text-sm font-medium">{o.comparisonTitle}</h4>
        <p className="text-sm text-muted-foreground">{o.noComparison}</p>
      </div>
    );
  }

  return (
    <div className="space-y-3">
      <div className="space-y-1">
        <h4 className="text-sm font-medium">{o.comparisonTitle}</h4>
        <p className="text-xs text-muted-foreground">{o.comparisonNote(PERCENT.format(comparison.tolerance))}</p>
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <caption className="sr-only">{o.comparisonCaption}</caption>
            <thead>
              <tr className="border-b text-left text-muted-foreground">
                <th scope="col" className="py-1.5 pr-3 font-medium">
                  {o.figureHeader}
                </th>
                {[o.pairs, o.within, o.share].map((label) => (
                  <th key={label} scope="col" className="py-1.5 pl-3 text-right font-medium">
                    {label}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {comparison.figures.map((f) => (
                <tr key={f.figure} className="border-b last:border-0">
                  <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                    {o.figures[f.figure] ?? f.figure}
                  </th>
                  <td className="py-1.5 pl-3 text-right tabular-nums">{f.pairs}</td>
                  <td className="py-1.5 pl-3 text-right tabular-nums">{f.within}</td>
                  <td className="py-1.5 pl-3 text-right tabular-nums">{PERCENT.format(f.within / f.pairs)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
      {comparison.worst.length > 0 && (
        <div className="space-y-1">
          <h4 className="text-sm font-medium">{o.worstTitle}</h4>
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <caption className="sr-only">{o.worstCaption}</caption>
              <thead>
                <tr className="border-b text-left text-muted-foreground">
                  {[o.stock, o.year, o.figureHeader].map((label) => (
                    <th key={label} scope="col" className="py-1.5 pr-3 font-medium">
                      {label}
                    </th>
                  ))}
                  <th scope="col" className="py-1.5 pl-3 text-right font-medium">
                    {o.difference}
                  </th>
                </tr>
              </thead>
              <tbody>
                {comparison.worst.map((w) => (
                  <tr key={`${w.instrumentKey}-${w.fiscalYear}-${w.figure}`} className="border-b last:border-0">
                    <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                      {w.instrumentKey}
                    </th>
                    <td className="py-1.5 pr-3 tabular-nums">{w.fiscalYear}</td>
                    <td className="py-1.5 pr-3">{o.figures[w.figure] ?? w.figure}</td>
                    <td className="py-1.5 pl-3 text-right tabular-nums">{PERCENT.format(w.relative)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
}

/** What the official sources (SEC, later ESEF) have loaded: coverage per region and source, the biggest companies left without a stock, and how Yahoo compares. */
export function OfficialCoverageSection() {
  const o = useT().market.admin.official;
  const coverage = useOfficialCoverage();

  return (
    <section className="space-y-3" aria-label={o.title}>
      <h3 className="text-sm font-medium">{o.title}</h3>
      {coverage.isPending && <Skeleton className="h-20 w-full" />}
      <ErrorNotice error={coverage.error} />
      {coverage.data &&
        (coverage.data.rows.length === 0 && coverage.data.progress.length === 0 ? (
          <p className="text-sm text-muted-foreground">{o.none}</p>
        ) : (
          <>
            <Progress coverage={coverage.data} />
            {coverage.data.rows.length > 0 && <Coverage coverage={coverage.data} />}
            <Countries coverage={coverage.data} />
            <Unlinked coverage={coverage.data} />
            <Comparison coverage={coverage.data} />
          </>
        ))}
    </section>
  );
}
