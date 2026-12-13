import { Alert, AlertDescription } from '@/components/ui/alert';
import type { RulePreview } from '@/hooks/data/rules';
import { formatDate, formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

/** What the rule as written would do to the history. A dry run: nothing is stored. */
export function RulePreviewPanel({ preview, pending }: { preview: RulePreview | undefined; pending: boolean }) {
  const t = useT();
  const p = t.rules.preview;
  const ruleErrors: Record<string, string> = p.errors;
  if (!preview) return <p className="text-sm text-muted-foreground">{pending ? p.checking : p.appearsWhenComplete}</p>;

  // An error shown for an earlier state of the rule (a condition still half typed) would only flash: wait for the answer to the current one.
  if (preview.errors.length > 0 && pending) {
    return <p className="text-sm text-muted-foreground">{p.checking}</p>;
  }

  if (preview.errors.length > 0) {
    return (
      <Alert variant="destructive">
        <AlertDescription>
          <ul className="list-disc pl-4">
            {preview.errors.map((e, i) => (
              <li key={i}>
                {ruleErrors[e.code] ?? e.code} <span className="text-xs opacity-70">({e.location})</span>
              </li>
            ))}
          </ul>
        </AlertDescription>
      </Alert>
    );
  }

  return (
    <div className={`space-y-3 ${pending ? 'opacity-60' : ''}`} aria-busy={pending}>
      <p className="text-sm">
        {p.matches} <strong>{preview.matched}</strong> {p.of} {preview.scanned} {p.movements}
        {preview.matchedTotals.length > 0 && (
          <> ({preview.matchedTotals.map((t) => formatMoney(t.total, t.currency)).join(' · ')})</>
        )}
        {p.appliedChanges} <strong>{preview.changed}</strong>.
      </p>
      {preview.lockedMatched > 0 && (
        <p className="text-sm text-muted-foreground">{p.lockedMatched(preview.lockedMatched)}</p>
      )}
      {preview.exceedsLimit && (
        <Alert variant="destructive">
          <AlertDescription>{p.tooMany}</AlertDescription>
        </Alert>
      )}
      {preview.sample.length > 0 && (
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="border-b text-left text-muted-foreground">
                <th className="py-1.5 pr-3 font-medium">{p.date}</th>
                <th className="py-1.5 pr-3 text-right font-medium">{p.amount}</th>
                <th className="py-1.5 pr-3 font-medium">{p.movement}</th>
                <th className="py-1.5 font-medium">{p.beforeAfter}</th>
              </tr>
            </thead>
            <tbody>
              {preview.sample.map((s) => (
                <tr key={s.transactionId} className="border-b">
                  <td className="py-1.5 pr-3 whitespace-nowrap">{formatDate(s.bookingDate)}</td>
                  <td className="py-1.5 pr-3 text-right whitespace-nowrap tabular-nums">
                    {formatMoney(s.amount, s.currency)}
                  </td>
                  <td className="max-w-56 truncate py-1.5 pr-3">{s.counterpartyName ?? s.description}</td>
                  <td className="py-1.5">
                    {s.beforeCategory ?? p.uncategorised} → {s.afterCategory ?? p.uncategorised}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
