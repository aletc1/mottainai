import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Button } from '@/components/ui/button';
import { useQueueMarketRun } from '@/hooks/data/market-admin';
import { useT } from '@/lib/i18n/use-t';

const VENUES = ['XETR', 'BME', 'XPAR', 'XAMS', 'XMIL', 'XSWX', 'XLON', 'XNYS', 'XNAS', 'COMEX'];

export interface RunAction {
  kind: string;
  label: string;
}

/**
 * The buttons that queue a refresh run, kept at the top of the tab they belong to and sticky, so they are never buried between tables.
 * The result of the last click ("Queued." or the error) is shown next to them.
 */
export function RunActions({ actions, withVenue = false }: { actions: RunAction[]; withVenue?: boolean }) {
  const a = useT().market.admin;
  const queue = useQueueMarketRun();
  const [venue, setVenue] = useState('XETR');

  return (
    <div
      role="group"
      aria-label={a.refreshNow}
      className="sticky top-0 z-10 -mx-1 space-y-1 border-b bg-background/95 px-1 py-2 backdrop-blur"
    >
      <div className="flex flex-wrap items-center gap-2">
        <span className="text-sm font-medium">{a.refreshNow}</span>
        {actions.map((item) => (
          <Button
            key={item.kind}
            size="sm"
            variant="outline"
            disabled={queue.isPending}
            onClick={() => queue.mutate({ kind: item.kind })}
          >
            {item.label}
          </Button>
        ))}
        {withVenue && (
          <>
            <select
              aria-label={a.venue}
              className="rounded-md border bg-background px-2 py-1 text-sm"
              value={venue}
              onChange={(event) => setVenue(event.target.value)}
            >
              {VENUES.map((value) => (
                <option key={value} value={value}>
                  {value}
                </option>
              ))}
            </select>
            <Button
              size="sm"
              variant="outline"
              disabled={queue.isPending}
              onClick={() => queue.mutate({ kind: 'EndOfDay', scope: venue })}
            >
              {a.refreshEod}
            </Button>
          </>
        )}
        {queue.isSuccess && <span className="text-sm text-muted-foreground">{a.queued}</span>}
      </div>
      <ErrorNotice error={queue.error} />
    </div>
  );
}
