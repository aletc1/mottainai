import { HolderControl } from '@/components/dashboard/holder-control';
import { PeriodControl } from '@/components/dashboard/period-control';

/** The two global controls of the dashboard pages. */
export function FiltersBar() {
  return (
    <div className="flex flex-wrap items-center gap-x-4 gap-y-2" data-testid="filters-bar">
      <PeriodControl />
      <HolderControl />
    </div>
  );
}
