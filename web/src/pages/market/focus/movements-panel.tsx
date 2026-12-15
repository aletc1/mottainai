import { Link } from 'react-router';
import type { FocusChanges, FocusMovement, FunnelQuotedParameters } from '@/hooks/data/market-focus';
import { formatDay } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { movementSentence, stageName } from '@/pages/market/focus/reasons';

const BIGGEST = 5;

function Name({ movement }: { movement: FocusMovement }) {
  return (
    <Link to={`/market/${encodeURIComponent(movement.key)}`} className="font-medium hover:underline">
      {movement.name}
    </Link>
  );
}

/** The movements of a week for one scope: who entered, who left and why in plain words, and the biggest moves. Stored with the run for the global list and each region, worked out for the others. */
export function MovementsPanel({
  changes,
  parameters,
  stored
}: {
  changes: FocusChanges;
  parameters: FunnelQuotedParameters;
  stored: boolean;
}) {
  const t = useT();
  const m = t.market.focus.movements;
  const entered = changes.movements
    .filter((x) => x.change === 'Entered')
    .sort((a, b) => (a.newRank ?? 0) - (b.newRank ?? 0));
  const exited = changes.movements
    .filter((x) => x.change === 'Exited')
    .sort((a, b) => (a.previousRank ?? 0) - (b.previousRank ?? 0));
  const moved = changes.movements
    .filter((x) => x.change === 'Moved' && x.previousRank !== null && x.newRank !== null)
    .sort((a, b) => Math.abs(b.previousRank! - b.newRank!) - Math.abs(a.previousRank! - a.newRank!))
    .slice(0, BIGGEST);
  const paramsChanged = changes.movements.some((x) => x.reason === 'Params');

  return (
    <section aria-labelledby="focus-movements" className="space-y-3">
      <h2 id="focus-movements" className="text-lg font-medium">
        {m.title}
      </h2>
      <p className="text-sm text-muted-foreground">
        {changes.previous ? m.previous(formatDay(changes.previous.asOf)) : m.first}{' '}
        {stored ? m.storedNote : m.computedNote}
      </p>
      {paramsChanged && <p className="rounded-lg bg-muted px-3 py-2 text-sm">{m.paramsNote}</p>}
      {changes.movements.length === 0 && <p className="text-sm">{m.none}</p>}

      {entered.length > 0 && (
        <div>
          <h3 className="mb-1 text-sm font-medium">{m.entered}</h3>
          <ul className="space-y-1 text-sm" data-testid="movements-entered">
            {entered.map((x) => (
              <li key={x.key}>
                <Name movement={x} /> {m.enteredLine(x.newRank ?? 0)}
              </li>
            ))}
          </ul>
        </div>
      )}

      {exited.length > 0 && (
        <div>
          <h3 className="mb-1 text-sm font-medium">{m.exited}</h3>
          <ul className="space-y-1 text-sm" data-testid="movements-exited">
            {exited.map((x) => {
              const stopped =
                x.newRank === null && x.newStage !== null && x.newStage < 5
                  ? ` (${m.stage(stageName(x.newStage, t))})`
                  : '';
              return (
                <li key={x.key}>
                  <Name movement={x} /> {m.exitedLine(x.previousRank, x.newRank, movementSentence(x, parameters, t))}
                  {stopped}
                </li>
              );
            })}
          </ul>
        </div>
      )}

      {moved.length > 0 && (
        <div>
          <h3 className="mb-1 text-sm font-medium">{m.biggest}</h3>
          <ul className="space-y-1 text-sm" data-testid="movements-moved">
            {moved.map((x) => (
              <li key={x.key}>
                <Name movement={x} /> {m.movedLine(x.previousRank!, x.newRank!)}
              </li>
            ))}
          </ul>
        </div>
      )}
    </section>
  );
}
