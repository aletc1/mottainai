import { Info } from 'lucide-react';
import { useId, useState, type ReactNode } from 'react';
import { Card, CardContent } from '@/components/ui/card';
import { useT } from '@/lib/i18n/use-t';
import { sourceLine } from '@/lib/market';

/**
 * A block of the asset page: its title, an (i) that explains it in plain words, and where its figures come from and when they were fetched.
 * A block that applies but has no data says so with the reason (`empty`), never a blank.
 */
export function BlockCard({
  title,
  info,
  source,
  fetchedAt,
  sourceText,
  empty,
  children
}: {
  title: string;
  info: string;
  source?: string | null;
  fetchedAt?: string | null;
  /** Instead of a single source: a line already written, such as several sources joined. */
  sourceText?: string;
  empty?: string;
  children?: ReactNode;
}) {
  const t = useT();
  const [open, setOpen] = useState(false);
  const id = useId();
  const line = sourceText ?? sourceLine(source, fetchedAt, t);

  return (
    <Card>
      <CardContent className="space-y-4">
        <div className="flex flex-wrap items-start justify-between gap-2">
          <div className="flex items-center gap-1.5">
            <h2 className="text-lg font-medium">{title}</h2>
            <button
              type="button"
              aria-expanded={open}
              aria-controls={id}
              aria-label={t.market.page.whatIs(title)}
              onClick={() => setOpen((value) => !value)}
              className="rounded-full p-1 text-muted-foreground hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
            >
              <Info className="size-4" aria-hidden="true" />
            </button>
          </div>
          {line && <p className="text-xs text-muted-foreground">{line}</p>}
        </div>
        {open && (
          <p id={id} className="rounded-lg bg-muted px-3 py-2 text-sm">
            {info}
          </p>
        )}
        {empty ? <p className="text-sm text-muted-foreground">{empty}</p> : children}
      </CardContent>
    </Card>
  );
}

/** A label with its value, for the grids of figures. */
export function Fact({ label, value, hint }: { label: string; value: ReactNode; hint?: string }) {
  return (
    <div className="space-y-0.5">
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className="text-sm font-medium tabular-nums">{value}</dd>
      {hint && <dd className="text-xs text-muted-foreground">{hint}</dd>}
    </div>
  );
}

export function FactGrid({ children }: { children: ReactNode }) {
  return <dl className="grid grid-cols-2 gap-x-4 gap-y-4 sm:grid-cols-3 lg:grid-cols-4">{children}</dl>;
}
