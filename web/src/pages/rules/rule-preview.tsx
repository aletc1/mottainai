import { Alert, AlertDescription } from '@/components/ui/alert';
import type { RulePreview } from '@/hooks/data/rules';
import { formatDate, formatMoney } from '@/lib/format';

const ruleErrors: Record<string, string> = {
  'unknown-field': 'Unknown field',
  'unknown-operator': 'This operator does not apply to that field',
  'invalid-value': 'The value is not valid',
  'value-required': 'A value is needed',
  'regex-invalid': 'The pattern is not a valid regular expression',
  'regex-too-long': 'The pattern is too long',
  'regex-unsupported': 'The pattern uses something not supported (lookarounds and back-references are not)',
  'invalid-iban': 'That is not a valid IBAN',
  'empty-group': 'Add at least one condition',
  'no-actions': 'Choose what the rule does',
  'too-deep': 'Too many nested groups',
  'too-many-conditions': 'Too many conditions'
};

/** What the rule as written would do to the history. A dry run: nothing is stored. */
export function RulePreviewPanel({ preview, pending }: { preview: RulePreview | undefined; pending: boolean }) {
  if (!preview)
    return (
      <p className="text-sm text-muted-foreground">
        {pending ? 'Checking…' : 'The preview appears when the rule is complete.'}
      </p>
    );

  // An error shown for an earlier state of the rule (a condition still half typed) would only flash: wait for the answer to the current one.
  if (preview.errors.length > 0 && pending) {
    return <p className="text-sm text-muted-foreground">Checking…</p>;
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
        Matches <strong>{preview.matched}</strong> of {preview.scanned} movements
        {preview.matchedTotals.length > 0 && (
          <> ({preview.matchedTotals.map((t) => formatMoney(t.total, t.currency)).join(' · ')})</>
        )}
        . Applying it would change <strong>{preview.changed}</strong>.
      </p>
      {preview.lockedMatched > 0 && (
        <p className="text-sm text-muted-foreground">
          {preview.lockedMatched} matching movement{preview.lockedMatched === 1 ? ' was' : 's were'} classified by hand
          and will not change.
        </p>
      )}
      {preview.exceedsLimit && (
        <Alert variant="destructive">
          <AlertDescription>That is too many movements to change at once. Narrow the rule.</AlertDescription>
        </Alert>
      )}
      {preview.sample.length > 0 && (
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="border-b text-left text-muted-foreground">
                <th className="py-1.5 pr-3 font-medium">Date</th>
                <th className="py-1.5 pr-3 text-right font-medium">Amount</th>
                <th className="py-1.5 pr-3 font-medium">Movement</th>
                <th className="py-1.5 font-medium">Before → after</th>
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
                    {s.beforeCategory ?? 'Uncategorised'} → {s.afterCategory ?? 'Uncategorised'}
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
