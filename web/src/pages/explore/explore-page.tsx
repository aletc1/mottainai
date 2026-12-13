import { useSearchParams } from 'react-router';
import { Segmented } from '@/components/dashboard/segmented';
import { useCategoryBreakdown } from '@/hooks/data/dashboard';
import { useDashboardFilters } from '@/hooks/use-dashboard-filters';
import type { Direction } from '@/lib/explore';
import { CategoryExplorer } from '@/pages/explore/category-explorer';
import { TagExplorer } from '@/pages/explore/tag-explorer';

/**
 * The spending explorer: the category tree (or the tags) for the period and holder in the address, one level at a time, down to the movements. Where it is
 * in the tree, the view and the direction are in the address too, so a place in it can be shared.
 */
export function ExplorePage() {
  const [params, setParams] = useSearchParams();
  const { api } = useDashboardFilters();
  const tree = params.get('tree') === 'tag' ? 'tag' : 'category';
  const direction: Direction = params.get('dir') === 'income' ? 'income' : 'spend';
  const view = params.get('view') === 'treemap' ? 'treemap' : 'bars';
  const currencyParam = params.get('c');
  const breakdown = useCategoryBreakdown(api, tree === 'category');
  const currencies = breakdown.data?.currencies.map((c) => c.currency) ?? [];

  const update = (change: (next: URLSearchParams) => void) => {
    const next = new URLSearchParams(params);
    change(next);
    setParams(next);
  };
  const goTo = (key: string | null) => {
    const next = new URLSearchParams(params);
    if (key) next.set('node', key);
    else next.delete('node');
    return `/explore?${next.toString()}`;
  };

  return (
    <div className="space-y-5">
      <h1 className="text-2xl font-semibold tracking-tight">Explore</h1>

      <div className="flex flex-wrap items-center gap-3">
        <Segmented
          label="What to explore"
          value={tree}
          options={[
            { value: 'category', label: 'Categories' },
            { value: 'tag', label: 'Tags' }
          ]}
          onChange={(value) =>
            update((next) => {
              next.set('tree', value);
              next.delete('node');
            })
          }
        />
        {tree === 'category' && (
          <Segmented
            label="Direction"
            value={direction}
            options={[
              { value: 'spend', label: 'Spending' },
              { value: 'income', label: 'Income' }
            ]}
            onChange={(value) =>
              update((next) => {
                next.set('dir', value);
                next.delete('node');
              })
            }
          />
        )}
        <Segmented
          label="View"
          value={view}
          options={[
            { value: 'bars', label: 'Bars' },
            { value: 'treemap', label: 'Treemap' }
          ]}
          onChange={(value) => update((next) => next.set('view', value))}
        />
        {tree === 'category' && currencies.length > 1 && (
          <label className="flex items-center gap-1.5 text-sm text-muted-foreground">
            Currency
            <select
              className="h-9 rounded-lg border bg-background px-2 text-sm text-foreground"
              value={currencyParam ?? currencies[0]}
              onChange={(event) => update((next) => next.set('c', event.target.value))}
            >
              {currencies.map((code) => (
                <option key={code} value={code}>
                  {code}
                </option>
              ))}
            </select>
          </label>
        )}
      </div>

      {tree === 'category' ? (
        <CategoryExplorer
          direction={direction}
          view={view}
          nodeParam={params.get('node')}
          currency={currencyParam}
          goTo={goTo}
        />
      ) : (
        <TagExplorer nodeParam={params.get('node')} view={view} currency={currencyParam} goTo={goTo} />
      )}
    </div>
  );
}
