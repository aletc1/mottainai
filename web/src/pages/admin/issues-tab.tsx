import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
  useMarketIssues,
  useSetInstrumentClass,
  useSetInstrumentSymbol,
  type MarketIssue
} from '@/hooks/data/market-admin';
import { useT } from '@/lib/i18n/use-t';

const CLASSES = ['stock', 'etp', 'crypto', 'index', 'commodity', 'cash', 'other'];

function IssueRow({ issue }: { issue: MarketIssue }) {
  const m = useT().market;
  const a = m.admin;
  const setClass = useSetInstrumentClass();
  const setSymbol = useSetInstrumentSymbol();
  const [symbol, setSymbolText] = useState('');
  return (
    <li className="space-y-2 px-3 py-2 text-sm">
      <div className="flex flex-wrap items-center gap-2">
        <span className="font-medium">{issue.name}</span>
        <span className="text-xs text-muted-foreground">{issue.isin ?? issue.key}</span>
        <Badge variant="secondary">{issue.reason === 'unclassified' ? a.classUnknown : a.noSymbol}</Badge>
        {issue.rawType && <span className="text-xs text-muted-foreground">{a.catalogueType(issue.rawType)}</span>}
      </div>
      <div className="flex flex-wrap items-center gap-2">
        <label className="flex items-center gap-1.5 text-xs">
          {a.class}
          <select
            className="rounded-md border bg-background px-2 py-1 text-sm"
            value={issue.assetClass}
            disabled={setClass.isPending}
            onChange={(event) => setClass.mutate({ key: issue.key, assetClass: event.target.value })}
          >
            {CLASSES.map((value) => (
              <option key={value} value={value}>
                {m.badge[value as keyof typeof m.badge]}
              </option>
            ))}
          </select>
        </label>
        <form
          className="flex items-center gap-1.5"
          onSubmit={(event) => {
            event.preventDefault();
            setSymbol.mutate({ key: issue.key, symbol: symbol.trim() }, { onSuccess: () => setSymbolText('') });
          }}
        >
          <Input
            aria-label={a.symbolFor(issue.name)}
            className="h-8 w-36"
            placeholder={a.symbolPlaceholder}
            value={symbol}
            maxLength={20}
            onChange={(event) => setSymbolText(event.target.value)}
          />
          <Button
            type="submit"
            size="sm"
            variant="outline"
            disabled={setSymbol.isPending || symbol.trim().length === 0}
          >
            {a.set}
          </Button>
        </form>
      </div>
      <ErrorNotice error={setClass.error ?? setSymbol.error} />
    </li>
  );
}

/** What needs a person's decision (an unclassified asset, a missing Yahoo symbol): a filterable list that scrolls inside its own box. */
export function IssuesTab() {
  const a = useT().market.admin;
  const issues = useMarketIssues();
  const [reason, setReason] = useState('');
  const [text, setText] = useState('');
  const needle = text.trim().toLowerCase();
  const all = issues.data ?? [];
  const shown = all.filter(
    (issue) =>
      (reason === '' || issue.reason === reason) &&
      (needle === '' || `${issue.name} ${issue.isin ?? ''} ${issue.key}`.toLowerCase().includes(needle))
  );
  const count = (value: string) => all.filter((issue) => issue.reason === value).length;

  return (
    <>
      <ErrorNotice error={issues.error} />
      {all.length === 0 && !issues.isPending && <p className="text-sm text-muted-foreground">{a.nothing}</p>}
      {all.length > 0 && (
        <div className="flex flex-wrap items-center gap-2">
          <Input
            aria-label={a.filterIssues}
            placeholder={a.filterIssues}
            className="h-8 w-56"
            value={text}
            onChange={(event) => setText(event.target.value)}
          />
          <select
            aria-label={a.issueReason}
            className="rounded-md border bg-background px-2 py-1 text-sm"
            value={reason}
            onChange={(event) => setReason(event.target.value)}
          >
            <option value="">{a.allReasons(all.length)}</option>
            <option value="unclassified">{`${a.classUnknown} (${count('unclassified')})`}</option>
            <option value="no-symbol">{`${a.noSymbol} (${count('no-symbol')})`}</option>
          </select>
          <span className="text-xs text-muted-foreground">{a.shown(shown.length)}</span>
        </div>
      )}
      <ul className="max-h-[32rem] divide-y overflow-y-auto rounded-lg border empty:hidden" aria-label={a.issues}>
        {shown.map((issue) => (
          <IssueRow key={`${issue.reason}-${issue.key}`} issue={issue} />
        ))}
      </ul>
    </>
  );
}
