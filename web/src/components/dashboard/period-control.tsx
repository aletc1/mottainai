import { ChevronLeft, ChevronRight } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { useDashboardFilters } from '@/hooks/use-dashboard-filters';
import { currentPeriod, customPeriod, shiftPeriod, type PeriodKind } from '@/lib/period';

const kinds: { value: PeriodKind; label: string }[] = [
  { value: 'month', label: 'Month' },
  { value: 'quarter', label: 'Quarter' },
  { value: 'year', label: 'Year' },
  { value: 'custom', label: 'Custom' }
];

/** Month, quarter, year or a custom range, with steps back and forward. The choice lives in the address. */
export function PeriodControl() {
  const { period, setPeriod, today } = useDashboardFilters();
  const next = shiftPeriod(period, 1);
  const previous = shiftPeriod(period, -1);

  function changeKind(kind: PeriodKind) {
    // Keep the anchor: the new period is the one of that kind that contains the start of the old one.
    setPeriod(kind === 'custom' ? customPeriod(period.from, period.to) : currentPeriod(kind, period.from));
  }

  return (
    <div role="group" aria-label="Period" className="flex flex-wrap items-center gap-1.5">
      <select
        aria-label="Period type"
        className="h-9 rounded-lg border bg-background px-2 text-sm"
        value={period.kind}
        onChange={(event) => changeKind(event.target.value as PeriodKind)}
      >
        {kinds.map((kind) => (
          <option key={kind.value} value={kind.value}>
            {kind.label}
          </option>
        ))}
      </select>

      {period.kind === 'custom' ? (
        <>
          <input
            type="date"
            aria-label="From"
            className="h-9 rounded-lg border bg-background px-2 text-sm"
            value={period.from}
            max={period.to}
            onChange={(event) => event.target.value && setPeriod(customPeriod(event.target.value, period.to))}
          />
          <input
            type="date"
            aria-label="To"
            className="h-9 rounded-lg border bg-background px-2 text-sm"
            value={period.to}
            min={period.from}
            onChange={(event) => event.target.value && setPeriod(customPeriod(period.from, event.target.value))}
          />
        </>
      ) : (
        <>
          <Button variant="outline" size="icon" aria-label="Previous period" onClick={() => setPeriod(previous)}>
            <ChevronLeft />
          </Button>
          <span
            aria-live="polite"
            className="inline-block min-w-28 text-center text-sm font-medium first-letter:uppercase"
          >
            {period.label}
          </span>
          <Button
            variant="outline"
            size="icon"
            aria-label="Next period"
            disabled={next.from > today}
            onClick={() => setPeriod(next)}
          >
            <ChevronRight />
          </Button>
        </>
      )}
    </div>
  );
}
