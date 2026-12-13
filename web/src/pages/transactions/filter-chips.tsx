import { X } from 'lucide-react';
import type { TransactionFilters } from '@/hooks/data/transactions';
import type { Chip } from '@/lib/filter-chips';
import { useT } from '@/lib/i18n/use-t';

export function FilterChips({ chips, onClear }: { chips: Chip[]; onClear: (key: keyof TransactionFilters) => void }) {
  const t = useT();
  if (chips.length === 0) return null;
  return (
    <ul aria-label={t.transactions.filters.active} className="flex flex-wrap gap-2">
      {chips.map((chip) => (
        <li key={chip.key}>
          <button
            type="button"
            onClick={() => onClear(chip.key)}
            aria-label={t.transactions.filters.remove(chip.label)}
            className="inline-flex min-h-8 items-center gap-1.5 rounded-full border bg-muted/50 px-3 text-sm hover:bg-muted"
          >
            {chip.label}
            <X className="size-3.5" aria-hidden="true" />
          </button>
        </li>
      ))}
    </ul>
  );
}
