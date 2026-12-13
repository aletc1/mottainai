import { useSearchParams } from 'react-router';
import { Segmented } from '@/components/dashboard/segmented';
import { useCategoryBreakdown } from '@/hooks/data/dashboard';
import { useDashboardFilters } from '@/hooks/use-dashboard-filters';
import { useT } from '@/lib/i18n/use-t';
import type { Direction } from '@/lib/explore';
import { parseNature, type NatureKey } from '@/lib/nature';
import { CategoryExplorer } from '@/pages/explore/category-explorer';
import { TagExplorer } from '@/pages/explore/tag-explorer';

/**
 * The spending explorer: the category tree (or the tags) for the period and holder in the address, one level at a time, down to the movements. Where it is
 * in the tree, the view and the direction are in the address too, so a place in it can be shared.
 */
export function ExplorePage() {
  const t = useT().explore;
  const [params, setParams] = useSearchParams();
  const { api } = useDashboardFilters();
  const tree = params.get('tree') === 'tag' ? 'tag' : 'category';
  const nature = parseNature(params.get('nature'));
  // A part of the spending split is spending by definition.
  const direction: Direction = params.get('dir') === 'income' && !nature ? 'income' : 'spend';
  const view = params.get('view') === 'treemap' ? 'treemap' : 'bars';
  const currencyParam = params.get('c');
  const breakdown = useCategoryBreakdown(api, tree === 'category', nature);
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

  const natureTo = (key: NatureKey | null) => {
    const next = new URLSearchParams(params);
    if (key) {
      next.set('nature', key);
      next.delete('dir');
    } else next.delete('nature');
    return `/explore?${next.toString()}`;
  };

  return (
    <div className="space-y-5">
      <h1 className="text-2xl font-semibold tracking-tight">{t.title}</h1>

      <div className="flex flex-wrap items-center gap-3">
        <Segmented
          label={t.whatToExplore}
          value={tree}
          options={[
            { value: 'category', label: t.categories },
            { value: 'tag', label: t.tags }
          ]}
          onChange={(value) =>
            update((next) => {
              next.set('tree', value);
              next.delete('node');
              next.delete('nature');
            })
          }
        />
        {tree === 'category' && (
          <Segmented
            label={t.direction}
            value={direction}
            options={[
              { value: 'spend', label: t.spending },
              { value: 'income', label: t.income }
            ]}
            onChange={(value) =>
              update((next) => {
                next.set('dir', value);
                next.delete('node');
                next.delete('nature');
              })
            }
          />
        )}
        <Segmented
          label={t.view}
          value={view}
          options={[
            { value: 'bars', label: t.bars },
            { value: 'treemap', label: t.treemap }
          ]}
          onChange={(value) => update((next) => next.set('view', value))}
        />
        {tree === 'category' && currencies.length > 1 && (
          <label className="flex items-center gap-1.5 text-sm text-muted-foreground">
            {t.currency}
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
          nature={nature}
          natureTo={natureTo}
        />
      ) : (
        <TagExplorer nodeParam={params.get('node')} view={view} currency={currencyParam} goTo={goTo} />
      )}
    </div>
  );
}
