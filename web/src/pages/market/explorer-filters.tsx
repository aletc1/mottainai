import { SlidersHorizontal } from 'lucide-react';
import { useState } from 'react';
import { Modal } from '@/components/modal';
import { Button } from '@/components/ui/button';
import { isRegion, type FocusScope } from '@/lib/focus-scope';
import {
  countExplorerFilters,
  narrowsToStocks,
  NO_EXPLORER_FILTERS,
  type ExplorerFilterValues
} from '@/lib/explorer-filters';
import { useT } from '@/lib/i18n/use-t';
import { cn } from '@/lib/utils';
import { ScopeSelector } from '@/pages/market/focus/scope-selector';

function FilterChip({ active, label, onClick }: { active: boolean; label: string; onClick: () => void }) {
  return (
    <button
      type="button"
      aria-pressed={active}
      onClick={onClick}
      className={cn(
        'min-h-8 rounded-full border px-3 text-sm font-medium transition-colors',
        active ? 'border-foreground bg-foreground text-background' : 'text-muted-foreground hover:text-foreground'
      )}
    >
      {label}
    </button>
  );
}

function Controls({
  filters,
  onChange
}: {
  filters: ExplorerFilterValues;
  onChange: (next: ExplorerFilterValues) => void;
}) {
  const f = useT().market.focus;
  const scope: FocusScope = {
    region: isRegion(filters.region) ? filters.region : undefined,
    sector: filters.sector,
    industry: filters.industry
  };
  const setScope = (next: FocusScope) =>
    onChange({ ...filters, region: next.region, sector: next.sector, industry: next.industry });
  return (
    <div className="space-y-3">
      <div className="flex flex-wrap gap-2" role="group" aria-label={f.explorer.filters}>
        <FilterChip
          active={filters.inFocus}
          label={f.explorer.inFocus}
          onClick={() => onChange({ ...filters, inFocus: !filters.inFocus })}
        />
        <FilterChip
          active={filters.screen}
          label={f.explorer.screen}
          onClick={() => onChange({ ...filters, screen: !filters.screen })}
        />
        <FilterChip
          active={filters.noAlerts}
          label={f.explorer.noAlerts}
          onClick={() => onChange({ ...filters, noAlerts: !filters.noAlerts })}
        />
        <FilterChip
          active={filters.noDebtAlerts}
          label={f.explorer.noDebtAlerts}
          onClick={() => onChange({ ...filters, noDebtAlerts: !filters.noDebtAlerts })}
        />
      </div>
      <ScopeSelector scope={scope} indexKeys={[]} onChange={(next) => setScope(next)} label={f.explorer.filters} />
    </div>
  );
}

/**
 * The explorer's filters: chips and selects on a wide screen, a "Filters (n)" button that opens a sheet on a phone. Both edit the same values, which the page keeps in the address.
 * They apply before the counts, so the type chips still add up; the other types drop to zero, as the note says.
 */
export function ExplorerFilters({
  filters,
  onChange
}: {
  filters: ExplorerFilterValues;
  onChange: (next: ExplorerFilterValues) => void;
}) {
  const f = useT().market.focus.explorer;
  const [open, setOpen] = useState(false);
  const active = countExplorerFilters(filters);
  return (
    <div className="space-y-2" data-testid="explorer-filters">
      <div className="hidden md:block">
        <Controls filters={filters} onChange={onChange} />
      </div>
      <div className="flex items-center gap-2 md:hidden">
        <Button variant="outline" onClick={() => setOpen(true)} aria-haspopup="dialog">
          <SlidersHorizontal aria-hidden="true" />
          {f.openFilters(active)}
        </Button>
      </div>
      {open && (
        <Modal title={f.sheetTitle} onClose={() => setOpen(false)}>
          <Controls filters={filters} onChange={onChange} />
          <div className="flex justify-between gap-2">
            <Button variant="ghost" onClick={() => onChange(NO_EXPLORER_FILTERS)} disabled={active === 0}>
              {f.clear}
            </Button>
            <Button onClick={() => setOpen(false)}>{f.done}</Button>
          </div>
        </Modal>
      )}
      {narrowsToStocks(filters) && (
        <p className="flex flex-wrap items-center gap-2 text-xs text-muted-foreground">
          {f.stocksOnly}
          <Button
            variant="link"
            size="sm"
            className="hidden h-auto p-0 md:inline-flex"
            onClick={() => onChange(NO_EXPLORER_FILTERS)}
          >
            {f.clear}
          </Button>
        </p>
      )}
    </div>
  );
}
