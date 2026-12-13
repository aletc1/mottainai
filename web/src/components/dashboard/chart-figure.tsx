import { Table2 } from 'lucide-react';
import { useId, useState, type ReactNode } from 'react';
import { Button } from '@/components/ui/button';
import { useT } from '@/lib/i18n/use-t';
import { cn } from '@/lib/utils';

/**
 * A chart with what a person who cannot see it needs: a title, a one-sentence summary of what it shows (the figure is named by both), the legend, and a
 * button that swaps in the table of the same numbers. The chart itself is Recharts with its keyboard layer on.
 */
export function ChartFigure({
  title,
  summary,
  legend,
  table,
  children,
  className
}: {
  title: string;
  summary: string;
  legend?: ReactNode;
  /** Omit it when the page shows the table itself next to the chart: there is nothing to swap in. */
  table?: ReactNode;
  children: ReactNode;
  className?: string;
}) {
  const t = useT();
  const id = useId();
  const [showTable, setShowTable] = useState(false);

  return (
    <figure className={cn('space-y-3', className)} aria-labelledby={`${id}-title`} aria-describedby={`${id}-summary`}>
      <figcaption className="flex flex-wrap items-start justify-between gap-2">
        <div className="space-y-0.5">
          <h3 id={`${id}-title`} className="text-base font-medium">
            {title}
          </h3>
          <p id={`${id}-summary`} className="text-sm text-muted-foreground">
            {summary}
          </p>
        </div>
        {table && (
          <Button
            variant="ghost"
            size="sm"
            aria-expanded={showTable}
            aria-controls={`${id}-table`}
            onClick={() => setShowTable((value) => !value)}
          >
            <Table2 />
            {showTable ? t.dashboard.showChart : t.dashboard.showTable}
          </Button>
        )}
      </figcaption>
      {legend && <div className="flex flex-wrap gap-x-4 gap-y-1 text-sm">{legend}</div>}
      <div id={`${id}-table`}>{showTable && table ? table : children}</div>
    </figure>
  );
}

/** A legend entry: a swatch and the name in the normal text colour, never the series colour. */
export function LegendItem({ color, label, dashed }: { color: string; label: string; dashed?: boolean }) {
  return (
    <span className="inline-flex items-center gap-1.5">
      <span
        aria-hidden="true"
        className={cn('inline-block h-2.5', dashed ? 'w-4 border-t-2 border-dashed' : 'w-2.5 rounded-xs')}
        style={dashed ? { borderColor: color } : { backgroundColor: color }}
      />
      {label}
    </span>
  );
}
