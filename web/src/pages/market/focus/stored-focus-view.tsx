import { Alert, AlertDescription } from '@/components/ui/alert';
import { formatDay } from '@/lib/format';
import { isGlobalScope, parseScope } from '@/lib/focus-scope';
import { useT } from '@/lib/i18n/use-t';
import { loadStoredFocus } from '@/lib/stored-focus';
import { FocusRows } from '@/pages/market/focus/focus-rows';
import { scopeName } from '@/pages/market/focus/scope-name';

/**
 * The last list of "En el foco" that loaded on this device, with the date it was loaded, for when there is no connection: public market data only (never the family's marks), kept in
 * `localStorage` and listed on the privacy notice. The page shows it when its request cannot be made, and the offline page shows it when the app is opened with no connection at all.
 */
export function StoredFocusView() {
  const t = useT();
  const f = t.market.focus;
  const stored = loadStoredFocus();
  if (!stored) {
    return (
      <Alert>
        <AlertDescription>{f.states.offlineNone}</AlertDescription>
      </Alert>
    );
  }
  const scope = parseScope(stored.scope) ?? {};
  const name = scopeName(scope, t);
  return (
    <section aria-label={f.states.loading} className="space-y-3 text-left">
      <Alert>
        <AlertDescription>{f.states.offline(formatDay(stored.loadedAt))}</AlertDescription>
      </Alert>
      <h2 className="text-lg font-medium">{name}</h2>
      <p className="text-sm text-muted-foreground">
        {f.week.runOf(formatDay(stored.list.run.asOf))} · {f.states.loadedOn(formatDay(stored.loadedAt))}
      </p>
      <FocusRows
        list={stored.list}
        scope={scope}
        scopeIsGlobal={isGlobalScope(scope)}
        caption={f.list.caption(name, formatDay(stored.list.run.asOf))}
      />
    </section>
  );
}
