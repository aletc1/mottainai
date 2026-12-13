import { X } from 'lucide-react';
import type { TransactionFilters } from '@/hooks/data/transactions';
import type { Chip } from '@/lib/filter-chips';

export function FilterChips({ chips, onClear }: { chips: Chip[]; onClear: (key: keyof TransactionFilters) => void }) {
  if (chips.length === 0) return null;
  return (
    <ul aria-label="Active filters" className="flex flex-wrap gap-2">
      {chips.map((chip) => (
        <li key={chip.key}>
          <button
            type="button"
            onClick={() => onClear(chip.key)}
            aria-label={`Remove filter: ${chip.label}`}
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
