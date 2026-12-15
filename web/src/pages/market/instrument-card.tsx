import { Link } from 'react-router';
import { Badge } from '@/components/ui/badge';
import type { InstrumentSummary } from '@/hooks/data/market';
import { useT } from '@/lib/i18n/use-t';
import { formatDay } from '@/lib/format';
import { cardSubtitle, classLabel } from '@/lib/market';
import { ChecksCounts } from '@/pages/market/checks/checks-counts';

/** The logo of a company, or its initials when it has none or the image does not load. The logo host is a third party: no referrer is sent to it. */
export function InstrumentLogo({
  name,
  url,
  size = 'md'
}: {
  name: string;
  url: string | null;
  size?: 'sm' | 'md' | 'lg';
}) {
  const box = size === 'lg' ? 'size-14 text-lg' : size === 'sm' ? 'size-7 text-xs' : 'size-10 text-sm';
  const initials = name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((word) => word[0]?.toUpperCase())
    .join('');
  return url ? (
    <img
      src={url}
      alt=""
      loading="lazy"
      referrerPolicy="no-referrer"
      className={`${box} shrink-0 rounded-lg border bg-white object-contain p-1`}
    />
  ) : (
    <span
      aria-hidden="true"
      className={`${box} flex shrink-0 items-center justify-center rounded-lg bg-muted font-medium text-foreground`}
    >
      {initials}
    </span>
  );
}

/** One instrument of the explorer: logo, name, what it is, and the derivatives it has. */
export function InstrumentCard({ instrument }: { instrument: InstrumentSummary }) {
  const t = useT();
  const subtitle = cardSubtitle(instrument, t);
  const identity = [instrument.ticker, instrument.isin].filter(Boolean).join(' · ');
  return (
    <Link
      to={`/market/${encodeURIComponent(instrument.key)}`}
      className="flex gap-3 rounded-xl border p-3 transition-colors hover:bg-muted/50 focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
    >
      <InstrumentLogo name={instrument.name} url={instrument.logoUrl} />
      <div className="min-w-0 flex-1 space-y-1">
        <p className="truncate text-sm font-medium">{instrument.name}</p>
        {subtitle && <p className="truncate text-xs text-muted-foreground">{subtitle}</p>}
        <div className="flex flex-wrap items-center gap-1">
          <Badge variant="secondary">{classLabel(instrument.assetClass, instrument.etpKind, t)}</Badge>
          {instrument.derivatives.map((derivative) => (
            <Badge key={derivative} variant="outline">
              {derivative}
            </Badge>
          ))}
          {instrument.analysis && (
            <Badge variant="outline">
              {instrument.analysis.outOfDate
                ? t.market.analysis.markOutOfDate
                : t.market.analysis.markDate(formatDay(instrument.analysis.savedAt))}
            </Badge>
          )}
        </div>
        {instrument.focus && (
          <p>
            <Badge variant="outline" aria-label={t.market.focus.explorer.focusBadgeLabel(instrument.focus.rank)}>
              {t.market.focus.explorer.focusBadge(instrument.focus.rank)}
            </Badge>
          </p>
        )}
        {instrument.checks && (
          <p>
            <ChecksCounts summary={instrument.checks} />
          </p>
        )}
        {instrument.screen && (
          <p>
            <Badge variant="outline" aria-label={t.market.focus.explorer.screenBadgeLabel(instrument.screen)}>
              {t.market.focus.explorer.screenBadge(instrument.screen)}
            </Badge>
          </p>
        )}
        {identity && <p className="truncate text-xs text-muted-foreground tabular-nums">{identity}</p>}
      </div>
    </Link>
  );
}
