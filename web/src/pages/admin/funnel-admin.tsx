import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Skeleton } from '@/components/ui/skeleton';
import { useFunnelAdmin, type FunnelAdminDetail } from '@/hooks/data/market-admin';
import { formatDateTime } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { isGuid } from '@/lib/utils';

const REGION_ORDER = ['US', 'Europe', 'Japan', 'AsiaPacific', 'Canada', 'Other', 'None'];

const sortRegions = (regions: Iterable<string>) =>
  [...new Set(regions)].sort((a, b) => REGION_ORDER.indexOf(a) - REGION_ORDER.indexOf(b));

function CountTable({
  caption,
  firstColumn,
  rows,
  rowLabel,
  total
}: {
  caption: string;
  firstColumn: string;
  rows: [string, Record<string, number>][];
  rowLabel: (key: string) => string;
  total: string;
}) {
  const a = useT().market.admin;
  const regionNames = a.regions as Record<string, string>;
  const regions = sortRegions(rows.flatMap(([, byRegion]) => Object.keys(byRegion)));
  return (
    <div className="overflow-x-auto">
      <table className="w-full text-sm">
        <caption className="sr-only">{caption}</caption>
        <thead>
          <tr className="border-b text-left text-muted-foreground">
            <th scope="col" className="py-1.5 pr-3 font-medium">
              {firstColumn}
            </th>
            {regions.map((region) => (
              <th key={region} scope="col" className="py-1.5 pl-3 text-right font-medium">
                {region === 'None' ? a.coverage.noRegion : (regionNames[region] ?? region)}
              </th>
            ))}
            <th scope="col" className="py-1.5 pl-3 text-right font-medium">
              {total}
            </th>
          </tr>
        </thead>
        <tbody>
          {rows.map(([key, byRegion]) => (
            <tr key={key} className="border-b last:border-0">
              <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                {rowLabel(key)}
              </th>
              {regions.map((region) => (
                <td key={region} className="py-1.5 pl-3 text-right tabular-nums">
                  {byRegion[region] ?? 0}
                </td>
              ))}
              <td className="py-1.5 pl-3 text-right font-medium tabular-nums">
                {Object.values(byRegion).reduce((sum, n) => sum + n, 0)}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function Detail({ detail }: { detail: FunnelAdminDetail }) {
  const f = useT().market.admin.funnel;
  const regionNames = useT().market.admin.regions as Record<string, string>;
  const stages = Object.entries(detail.counts.stages).sort(([a], [b]) => Number(a) - Number(b));
  const drops = Object.entries(detail.counts.dropped);
  const split = (prefix: string) =>
    drops
      .filter(([key]) => key.startsWith(`${prefix}:`))
      .map(([key, byRegion]) => [key.slice(prefix.length + 1), byRegion] as [string, Record<string, number>]);
  const dataDrops = split('Data');
  const filterDrops = split('Filter');
  const ruleLabel = (rule: string) => f.rules[rule] ?? rule;
  const freshness = sortRegions([...Object.keys(detail.fundamentalsAsOf), ...Object.keys(detail.pricesAsOf)]);

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center gap-2 text-sm">
        <Badge variant="secondary">{f.version(detail.paramsVersion, detail.paramsHash)}</Badge>
        {detail.paramsChanged && <Badge variant="outline">{f.changed}</Badge>}
      </div>

      <details className="rounded-lg border px-3 py-2 text-sm">
        <summary className="cursor-pointer font-medium">{f.parameters}</summary>
        <dl className="mt-2 grid grid-cols-1 gap-x-6 gap-y-1 sm:grid-cols-2">
          {Object.entries(detail.parameters).map(([name, value]) => (
            <div key={name} className="flex justify-between gap-3">
              <dt className="font-mono text-xs text-muted-foreground">{name}</dt>
              <dd className="tabular-nums">{Array.isArray(value) ? value.join(', ') : String(value)}</dd>
            </div>
          ))}
        </dl>
      </details>

      <div className="space-y-2">
        <h4 className="text-sm font-medium">{f.stages.title}</h4>
        <CountTable
          caption={f.stages.caption}
          firstColumn={f.stages.stage}
          total={f.stages.total}
          rows={stages}
          rowLabel={(stage) => `${stage} · ${f.stages.names[stage] ?? stage}`}
        />
      </div>

      {[
        { title: f.dataDrops, rows: dataDrops },
        { title: f.filterDrops, rows: filterDrops }
      ].map(({ title, rows }) => (
        <div key={title} className="space-y-2">
          <h4 className="text-sm font-medium">{title}</h4>
          {rows.length === 0 ? (
            <p className="text-sm text-muted-foreground">{f.noDrops}</p>
          ) : (
            <CountTable
              caption={f.dropCaption}
              firstColumn={f.rule}
              total={f.stages.total}
              rows={rows}
              rowLabel={ruleLabel}
            />
          )}
        </div>
      ))}

      {freshness.length > 0 && (
        <div className="space-y-2">
          <h4 className="text-sm font-medium">{f.freshness}</h4>
          <ul className="divide-y rounded-lg border text-sm">
            {freshness.map((region) => (
              <li key={region} className="flex flex-wrap items-center gap-x-4 gap-y-1 px-3 py-2">
                <span className="w-28 font-medium">{regionNames[region] ?? region}</span>
                {(
                  [
                    [f.fundamentals, detail.fundamentalsAsOf[region]],
                    [f.prices, detail.pricesAsOf[region]]
                  ] as const
                ).map(
                  ([label, range]) =>
                    range && (
                      <span key={label} className="text-xs text-muted-foreground">
                        {label}: {f.range(formatDateTime(range.oldest), formatDateTime(range.newest))}
                      </span>
                    )
                )}
              </li>
            ))}
          </ul>
        </div>
      )}

      <div className="space-y-2">
        <h4 className="text-sm font-medium">{f.top}</h4>
        <div className="grid gap-3 sm:grid-cols-2">
          {detail.top.map((region) => (
            <section key={region.region} className="rounded-lg border px-3 py-2">
              <h5 className="text-sm font-medium">{regionNames[region.region] ?? region.region}</h5>
              <ol className="mt-1 space-y-0.5 text-sm">
                {region.items.map((item) => (
                  <li key={item.key} className="flex justify-between gap-3">
                    <span>
                      {item.rank}. {item.name}
                    </span>
                    <span className="tabular-nums text-muted-foreground">{f.score(item.score.toFixed(1))}</span>
                  </li>
                ))}
              </ol>
            </section>
          ))}
        </div>
      </div>
    </div>
  );
}

/** The weekly funnel for the platform administrator: the run, its parameters and version, the counts per stage and region, what was dropped and why, and the top of each region. */
export function FunnelAdmin() {
  const f = useT().market.admin.funnel;
  const [selected, setSelected] = useState<string>();
  const funnel = useFunnelAdmin(selected && isGuid(selected) ? selected : undefined);
  const detail = funnel.data?.detail;
  const run = funnel.data?.runs.find((r) => r.id === detail?.id);

  return (
    <div className="space-y-3">
      <div>
        <h3 className="text-sm font-medium">{f.title}</h3>
        <p className="text-sm text-muted-foreground">{f.description}</p>
      </div>
      {funnel.isPending && <Skeleton className="h-20 w-full" />}
      <ErrorNotice error={funnel.error} />
      {funnel.data && funnel.data.runs.length === 0 && <p className="text-sm text-muted-foreground">{f.noRuns}</p>}
      {funnel.data && funnel.data.runs.length > 0 && (
        <div className="flex flex-wrap items-center gap-3 text-sm">
          <label className="flex items-center gap-2">
            {f.run}
            <select
              className="rounded-md border bg-background px-2 py-1 text-sm"
              value={detail?.id ?? ''}
              onChange={(event) => setSelected(event.target.value)}
            >
              {funnel.data.runs.map((item) => (
                <option key={item.id} value={item.id}>
                  {f.runOption(formatDateTime(item.asOf), item.paramsVersion)}
                </option>
              ))}
            </select>
          </label>
          {run && (
            <span className="text-xs text-muted-foreground">
              {f.summary(run.scored, run.evaluated, (run.durationMs / 1000).toFixed(1))}
            </span>
          )}
        </div>
      )}
      {detail && <Detail detail={detail} />}
    </div>
  );
}
