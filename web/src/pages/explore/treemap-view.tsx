import { useNavigate } from 'react-router';
import { ResponsiveContainer, Treemap } from 'recharts';
import { ChartFigure } from '@/components/dashboard/chart-figure';
import { DataTable } from '@/components/dashboard/data-table';
import { NEUTRAL_COLOR } from '@/lib/colors';
import { formatMoney, formatPercent } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import type { Bar } from '@/pages/explore/level-bars';

interface CellProps {
  x?: number;
  y?: number;
  width?: number;
  height?: number;
  name?: string;
  fill?: string;
  to?: string | null;
}

/** One rectangle: filled with the node's colour, a 2px gap of the page colour around it, and its name inside when it fits. */
function Cell({ x = 0, y = 0, width = 0, height = 0, name, fill, to }: CellProps) {
  const navigate = useNavigate();
  if (width <= 0 || height <= 0) return null;
  const fits = width > 70 && height > 28;
  return (
    <g
      role={to ? 'link' : undefined}
      aria-label={name}
      tabIndex={to ? 0 : undefined}
      style={{ cursor: to ? 'pointer' : 'default' }}
      onClick={() => to && void navigate(to)}
      onKeyDown={(event) => event.key === 'Enter' && to && void navigate(to)}
    >
      <rect x={x} y={y} width={width} height={height} rx={4} fill={fill} stroke="var(--background)" strokeWidth={2} />
      {fits && (
        <text
          x={x + 8}
          y={y + 18}
          fontSize={12}
          fill="#fff"
          style={{ paintOrder: 'stroke', stroke: 'rgb(0 0 0 / 55%)', strokeWidth: 2.5 }}
        >
          {name && name.length > Math.floor(width / 7)
            ? `${name.slice(0, Math.max(1, Math.floor(width / 7) - 1))}…`
            : name}
        </text>
      )}
    </g>
  );
}

/** The same level as the bars, as a treemap: area is the amount. The table behind it is the list of bars. */
export function TreemapView({
  bars,
  currency,
  title,
  nameHeader,
  whole
}: {
  bars: Bar[];
  currency: string;
  title: string;
  /** The first column of the table: what the rectangles are (categories or tags). */
  nameHeader: string;
  /** Everything the page is about; when given, the table also says what share of it each part is. */
  whole?: number;
}) {
  const t = useT().explore;
  const positive = bars.filter((bar) => bar.value > 0);
  const data = positive.map((bar) => ({
    name: bar.name || t.uncategorised,
    size: bar.value,
    fill: bar.color ?? NEUTRAL_COLOR,
    to: bar.to
  }));
  // Shares are of what the rectangles add up to: a refund bar can make the node's own total smaller than its parts.
  const shown = positive.reduce((sum, bar) => sum + bar.value, 0);
  const biggest = positive[0];

  return (
    <ChartFigure
      title={title}
      summary={
        biggest
          ? t.treemapFigure.biggest(
              biggest.name || t.uncategorised,
              formatPercent(biggest.value / shown),
              formatMoney(shown, currency)
            )
          : t.treemapFigure.nothing
      }
      table={
        <DataTable
          caption={t.treemapFigure.caption(title, currency)}
          columns={[
            { key: 'name', header: nameHeader },
            { key: 'amount', header: t.treemapFigure.amount, numeric: true },
            { key: 'share', header: t.treemapFigure.share, numeric: true },
            ...(whole && whole > 0 ? [{ key: 'ofTotal', header: t.treemapFigure.ofTotal, numeric: true }] : [])
          ]}
          rows={positive.map((bar) => ({
            name: bar.name || t.uncategorised,
            amount: formatMoney(bar.value, currency),
            share: formatPercent(bar.value / shown),
            ofTotal: whole && whole > 0 ? formatPercent(bar.value / whole) : ''
          }))}
        />
      }
    >
      <div className="h-72 w-full">
        <ResponsiveContainer width="100%" height="100%" initialDimension={{ width: 320, height: 288 }}>
          <Treemap data={data} dataKey="size" isAnimationActive={false} content={<Cell />} />
        </ResponsiveContainer>
      </div>
    </ChartFigure>
  );
}
