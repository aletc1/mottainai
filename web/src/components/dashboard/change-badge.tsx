import { ArrowDownRight, ArrowRight, ArrowUpRight } from 'lucide-react';
import { directionOf } from '@/lib/cashflow';
import { formatChange } from '@/lib/format';

/** A change as an arrow and a signed percentage: the direction is written, never only coloured. */
export function ChangeBadge({ ratio, label }: { ratio: number | null; label: string }) {
  if (ratio === null) {
    return <p className="text-xs text-muted-foreground">No data {label}</p>;
  }

  const direction = directionOf(ratio);
  const Icon = direction === 'up' ? ArrowUpRight : direction === 'down' ? ArrowDownRight : ArrowRight;
  const word = direction === 'up' ? 'Up' : direction === 'down' ? 'Down' : 'Unchanged';

  return (
    <p className="flex items-center gap-1 text-xs text-muted-foreground">
      <Icon className="size-3.5 shrink-0" aria-hidden="true" />
      <span>
        <span className="sr-only">{word} </span>
        <span className="font-medium text-foreground">{formatChange(ratio)}</span> {label}
      </span>
    </p>
  );
}
