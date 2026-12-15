import { changeScope, REGIONS, shownSector, type FocusScope, type ScopeField } from '@/lib/focus-scope';
import { SECTORS, industriesOf } from '@/lib/market-taxonomy';
import { useT } from '@/lib/i18n/use-t';

const SELECT =
  'min-h-9 w-full rounded-md border bg-background px-2 text-sm focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none';

/** The scope of a list as selectors: region, sector, industry (narrowed to the sector when one is chosen) and, only when some index has members, the index. */
export function ScopeSelector({
  scope,
  indexKeys,
  onChange,
  label
}: {
  scope: FocusScope;
  indexKeys: string[];
  onChange: (scope: FocusScope) => void;
  /** What the group is called for a screen reader; the weekly lists call it the scope of the list. */
  label?: string;
}) {
  const t = useT().market;
  const f = t.focus;
  const sectors = t.sectors as Record<string, string>;
  const industries = t.industries as Record<string, string>;
  const sector = shownSector(scope);
  const pick = (field: ScopeField) => (event: { target: { value: string } }) =>
    onChange(changeScope(scope, field, event.target.value));

  return (
    <div role="group" aria-label={label ?? f.scope.label} className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
      <label className="space-y-1 text-xs text-muted-foreground">
        {f.scope.region}
        <select
          className={SELECT}
          value={scope.region ?? ''}
          onChange={pick('region')}
          disabled={scope.index !== undefined}
        >
          <option value="">{f.scope.allRegions}</option>
          {REGIONS.map((region) => (
            <option key={region} value={region}>
              {f.regions[region]}
            </option>
          ))}
        </select>
      </label>
      <label className="space-y-1 text-xs text-muted-foreground">
        {f.scope.sector}
        <select className={SELECT} value={sector} onChange={pick('sector')} disabled={scope.index !== undefined}>
          <option value="">{f.scope.allSectors}</option>
          {SECTORS.map((key) => (
            <option key={key} value={key}>
              {sectors[key] ?? key}
            </option>
          ))}
        </select>
      </label>
      <label className="space-y-1 text-xs text-muted-foreground">
        {f.scope.industry}
        <select
          className={SELECT}
          value={scope.industry ?? ''}
          onChange={pick('industry')}
          disabled={scope.index !== undefined}
        >
          <option value="">{f.scope.allIndustries}</option>
          {sector
            ? industriesOf(sector).map((key) => (
                <option key={key} value={key}>
                  {industries[key] ?? key}
                </option>
              ))
            : SECTORS.map((owner) => (
                <optgroup key={owner} label={sectors[owner] ?? owner}>
                  {industriesOf(owner).map((key) => (
                    <option key={key} value={key}>
                      {industries[key] ?? key}
                    </option>
                  ))}
                </optgroup>
              ))}
        </select>
      </label>
      {indexKeys.length > 0 && (
        <label className="space-y-1 text-xs text-muted-foreground">
          {f.scope.index}
          <select className={SELECT} value={scope.index ?? ''} onChange={pick('index')}>
            <option value="">{f.scope.noIndex}</option>
            {indexKeys.map((key) => (
              <option key={key} value={key}>
                {key}
              </option>
            ))}
          </select>
        </label>
      )}
    </div>
  );
}
