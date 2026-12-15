import { useState, type FormEvent } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Skeleton } from '@/components/ui/skeleton';
import { useChecksAdmin, useSetCheckReference, type ChecksAdmin as ChecksAdminData } from '@/hooks/data/market-admin';
import { formatDate, formatDateTime } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { formatRatio } from '@/lib/market';

const LEVELS = ['Alert', 'Warn', 'Ok', 'Info', 'NoData', 'NotApplicable'] as const;

function ReferenceForm({ data }: { data: ChecksAdminData }) {
  const r = useT().market.checks.admin.reference;
  const save = useSetCheckReference();
  const [rate, setRate] = useState(data.reference ? String(+(data.reference.rate * 100).toFixed(4)) : '');
  const [label, setLabel] = useState(data.reference?.label ?? '');
  const [asOf, setAsOf] = useState(data.reference?.asOf ?? '');
  const [saved, setSaved] = useState(false);
  const value = Number(rate.replace(',', '.'));
  const valid = rate.trim() !== '' && Number.isFinite(value) && label.trim() !== '' && /^\d{4}-\d{2}-\d{2}$/.test(asOf);

  const submit = (event: FormEvent) => {
    event.preventDefault();
    setSaved(false);
    save.mutate({ rate: value / 100, label: label.trim(), asOf }, { onSuccess: () => setSaved(true) });
  };

  return (
    <div className="space-y-2">
      <h4 className="text-sm font-medium">{r.title}</h4>
      <p className="text-sm text-muted-foreground">{r.description}</p>
      <p className="text-sm">
        {data.reference
          ? r.current(formatRatio(data.reference.rate, 2), data.reference.label, formatDate(data.reference.asOf))
          : r.none}
      </p>
      <form onSubmit={submit} className="flex flex-wrap items-end gap-3">
        <div className="space-y-1">
          <Label htmlFor="check-ref-rate">{r.rate}</Label>
          <Input
            id="check-ref-rate"
            inputMode="decimal"
            className="w-32"
            value={rate}
            onChange={(e) => setRate(e.target.value)}
          />
        </div>
        <div className="space-y-1">
          <Label htmlFor="check-ref-label">{r.label}</Label>
          <Input
            id="check-ref-label"
            className="w-56"
            maxLength={120}
            value={label}
            onChange={(e) => setLabel(e.target.value)}
          />
        </div>
        <div className="space-y-1">
          <Label htmlFor="check-ref-date">{r.asOf}</Label>
          <Input
            id="check-ref-date"
            type="date"
            className="w-40"
            value={asOf}
            onChange={(e) => setAsOf(e.target.value)}
          />
        </div>
        <Button type="submit" size="sm" disabled={!valid || save.isPending}>
          {r.save}
        </Button>
        {saved && (
          <span role="status" className="text-sm text-muted-foreground">
            {r.saved}
          </span>
        )}
      </form>
      {save.error && <ErrorNotice error={save.error} />}
      {data.previousReferences.length > 0 && (
        <details className="text-sm">
          <summary className="cursor-pointer text-muted-foreground">{r.previous}</summary>
          <ul className="mt-1 space-y-0.5">
            {data.previousReferences.map((previous) => (
              <li key={`${previous.asOf}-${previous.rate}-${previous.label}`}>
                {r.current(formatRatio(previous.rate, 2), previous.label, formatDate(previous.asOf))}
              </li>
            ))}
          </ul>
        </details>
      )}
    </div>
  );
}

function Counts({ data }: { data: ChecksAdminData }) {
  const t = useT().market;
  const c = t.checks;
  const regionNames = t.admin.regions as Record<string, string>;
  const [region, setRegion] = useState('');
  const regions = [...new Set(data.counts.map((row) => row.region ?? ''))].sort();
  const names = c.lines as Record<string, { name: string }>;
  const checks = [...new Set(data.counts.map((row) => row.check))];
  const count = (check: string, level: string) =>
    data.counts
      .filter((row) => row.check === check && row.level === level && (region === '' || (row.region ?? '') === region))
      .reduce((sum, row) => sum + row.count, 0);

  return (
    <div className="space-y-2">
      <div className="flex flex-wrap items-center gap-3">
        <h4 className="text-sm font-medium">{c.admin.counts.title}</h4>
        <select
          aria-label={c.admin.counts.region}
          className="rounded-md border bg-background px-2 py-1 text-sm"
          value={region}
          onChange={(event) => setRegion(event.target.value)}
        >
          <option value="">{c.admin.counts.allRegions}</option>
          {regions
            .filter((value) => value !== '')
            .map((value) => (
              <option key={value} value={value}>
                {regionNames[value] ?? value}
              </option>
            ))}
        </select>
      </div>
      {checks.length === 0 ? (
        <p className="text-sm text-muted-foreground">{c.admin.counts.none}</p>
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <caption className="sr-only">{c.admin.counts.caption}</caption>
            <thead>
              <tr className="border-b text-left text-muted-foreground">
                <th scope="col" className="py-1.5 pr-3 font-medium">
                  {c.admin.counts.check}
                </th>
                {LEVELS.map((level) => (
                  <th key={level} scope="col" className="py-1.5 pl-3 text-right font-medium">
                    {c.levels[level]}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {checks.map((check) => (
                <tr key={check} className="border-b last:border-0" data-check={check}>
                  <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                    {names[check]?.name ?? check}
                  </th>
                  {LEVELS.map((level) => (
                    <td key={level} className="py-1.5 pl-3 text-right tabular-nums">
                      {count(check, level)}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

function Detail({ data }: { data: ChecksAdminData }) {
  const t = useT().market;
  const c = t.checks;
  const a = c.admin;
  const names = c.lines as Record<string, { name: string }>;
  const rules = t.admin.funnel.rules;
  const reasonLabel = (reason: string) => {
    const text = c.reason(reason, (rule) => rules[rule] ?? rule).replace(/^(Sin datos|No data): /, '');
    return text.charAt(0).toUpperCase() + text.slice(1);
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center gap-2 text-sm">
        <Badge variant="secondary">{a.version(data.paramsVersion, data.paramsHash.slice(0, 8))}</Badge>
        {data.paramsVersion === null && <Badge variant="outline">{a.unpublished}</Badge>}
      </div>

      <details className="rounded-lg border px-3 py-2 text-sm">
        <summary className="cursor-pointer font-medium">{a.thresholds}</summary>
        <dl className="mt-2 grid grid-cols-1 gap-x-6 gap-y-1 sm:grid-cols-2" aria-label={a.thresholdsCaption}>
          {Object.entries(data.parameters).map(([name, value]) => (
            <div key={name} className="flex justify-between gap-3">
              <dt className="font-mono text-xs text-muted-foreground">{name}</dt>
              <dd className="tabular-nums">{String(value)}</dd>
            </div>
          ))}
        </dl>
      </details>

      <ReferenceForm key={data.reference ? `${data.reference.asOf}-${data.reference.rate}` : 'none'} data={data} />

      <Counts data={data} />

      <div className="space-y-2">
        <h4 className="text-sm font-medium">{a.noData.title}</h4>
        {data.noDataReasons.length === 0 ? (
          <p className="text-sm text-muted-foreground">{a.noData.none}</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <caption className="sr-only">{a.noData.caption}</caption>
              <thead>
                <tr className="border-b text-left text-muted-foreground">
                  <th scope="col" className="py-1.5 pr-3 font-medium">
                    {a.counts.check}
                  </th>
                  <th scope="col" className="py-1.5 pr-3 font-medium">
                    {a.noData.reason}
                  </th>
                  <th scope="col" className="py-1.5 pl-3 text-right font-medium">
                    {a.noData.count}
                  </th>
                </tr>
              </thead>
              <tbody>
                {data.noDataReasons.map((row) => (
                  <tr key={`${row.check}-${row.reason}`} className="border-b last:border-0">
                    <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                      {names[row.check]?.name ?? row.check}
                    </th>
                    <td className="py-1.5 pr-3">{reasonLabel(row.reason)}</td>
                    <td className="py-1.5 pl-3 text-right tabular-nums">{row.count}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {data.mostAffected.length > 0 && (
        <div className="space-y-2">
          <h4 className="text-sm font-medium">{a.noData.stocksTitle}</h4>
          <ul className="divide-y rounded-lg border text-sm">
            {data.mostAffected.map((row) => (
              <li key={row.key} className="flex flex-wrap items-baseline justify-between gap-2 px-3 py-1.5">
                <span>
                  {row.name} <span className="text-xs text-muted-foreground">{row.key}</span>
                </span>
                <span className="text-xs text-muted-foreground">
                  {a.noData.checks}: {row.checks.map((check) => names[check]?.name ?? check).join(', ')}
                </span>
              </li>
            ))}
          </ul>
        </div>
      )}

      <div className="space-y-2">
        <h4 className="text-sm font-medium">{a.runs.title}</h4>
        {data.runs.length === 0 ? (
          <p className="text-sm text-muted-foreground">{a.runs.none}</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <caption className="sr-only">{a.runs.caption}</caption>
              <thead>
                <tr className="border-b text-left text-muted-foreground">
                  <th scope="col" className="py-1.5 pr-3 font-medium">
                    {a.runs.asOf}
                  </th>
                  <th scope="col" className="py-1.5 pl-3 text-right font-medium">
                    {a.runs.version}
                  </th>
                  <th scope="col" className="py-1.5 pl-3 text-right font-medium">
                    {a.runs.evaluated}
                  </th>
                  <th scope="col" className="py-1.5 pl-3 text-right font-medium">
                    {a.runs.changed}
                  </th>
                  <th scope="col" className="py-1.5 pl-3 text-right font-medium">
                    {a.runs.duration}
                  </th>
                </tr>
              </thead>
              <tbody>
                {data.runs.map((run) => (
                  <tr key={run.id} className="border-b last:border-0">
                    <td className="py-1.5 pr-3">{formatDateTime(run.asOf)}</td>
                    <td className="py-1.5 pl-3 text-right tabular-nums">{run.paramsVersion}</td>
                    <td className="py-1.5 pl-3 text-right tabular-nums">{run.evaluated}</td>
                    <td className="py-1.5 pl-3 text-right tabular-nums">{run.changed}</td>
                    <td className="py-1.5 pl-3 text-right tabular-nums">{Math.round(run.durationMs / 1000)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}

/** The warning checks in /admin: thresholds and version, the risk-free reference, the counts per level and check, and where data is missing. */
export function ChecksAdmin() {
  const a = useT().market.checks.admin;
  const query = useChecksAdmin();

  return (
    <section aria-labelledby="checks-admin-title" className="space-y-3 border-t pt-5">
      <h3 id="checks-admin-title" className="text-base font-medium">
        {a.title}
      </h3>
      <p className="text-sm text-muted-foreground">{a.description}</p>
      {query.isLoading && <Skeleton className="h-32 w-full" />}
      {query.error && <ErrorNotice error={query.error} />}
      {query.data && <Detail data={query.data} />}
    </section>
  );
}
