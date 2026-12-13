import { Search } from 'lucide-react';
import { useId, useMemo, useState } from 'react';
import { Link } from 'react-router';
import { useTree, type TreeNode } from '@/hooks/data/trees';
import { useDashboardFilters } from '@/hooks/use-dashboard-filters';
import { useT } from '@/lib/i18n/use-t';

const fold = (text: string) => text.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();

/** Finds any category or tag by the words of its path, and opens how it evolves. The links carry the period and holder in force. */
export function NodeSearch() {
  const t = useT().dashboard.search;
  const id = useId();
  const [text, setText] = useState('');
  const { search } = useDashboardFilters();
  const categories = useTree('categories');
  const tags = useTree('tags');

  const results = useMemo(() => {
    const words = fold(text).split(/\s+/).filter(Boolean);
    if (words.length === 0) return [];
    const pick = (nodes: TreeNode[] | undefined, route: string, label: string) =>
      (nodes ?? [])
        .filter((n) => words.every((w) => fold(n.path).includes(w)))
        .map((n) => ({ id: n.id, path: n.path, to: `/${route}/${n.id}`, label }));
    return [...pick(categories.data, 'categories', t.category), ...pick(tags.data, 'tags', t.tag)].slice(0, 8);
  }, [text, categories.data, tags.data, t]);

  return (
    <div className="relative w-full max-w-sm">
      <label htmlFor={id} className="sr-only">
        {t.label}
      </label>
      <Search
        className="pointer-events-none absolute top-2.5 left-2.5 size-4 text-muted-foreground"
        aria-hidden="true"
      />
      <input
        id={id}
        type="search"
        autoComplete="off"
        placeholder={t.placeholder}
        value={text}
        onChange={(event) => setText(event.target.value)}
        className="h-9 w-full rounded-lg border bg-background pr-2 pl-8 text-sm"
      />
      {text.trim() !== '' && (
        <ul
          aria-label={t.matches}
          className="absolute z-30 mt-1 w-full divide-y rounded-lg border bg-background shadow-md"
        >
          {results.length === 0 && <li className="px-3 py-2 text-sm text-muted-foreground">{t.nothing}</li>}
          {results.map((result) => (
            <li key={`${result.label}-${result.id}`}>
              <Link
                to={`${result.to}${search}`}
                onClick={() => setText('')}
                className="flex items-baseline justify-between gap-3 px-3 py-2 text-sm hover:bg-muted/50 focus-visible:bg-muted/50"
              >
                <span className="truncate">{result.path}</span>
                <span className="shrink-0 text-xs text-muted-foreground">{result.label}</span>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
