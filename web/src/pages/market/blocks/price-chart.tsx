import { CartesianGrid, Line, LineChart, XAxis, YAxis } from 'recharts';
import { ChartFigure } from '@/components/dashboard/chart-figure';
import { DataTable } from '@/components/dashboard/data-table';
import { Segmented } from '@/components/dashboard/segmented';
import { ErrorNotice } from '@/components/error-notice';
import { ChartContainer, ChartTooltip } from '@/components/ui/chart';
import { Skeleton } from '@/components/ui/skeleton';
import { useHistory, type Basis, type Range } from '@/hooks/data/market';
import { seriesVar } from '@/lib/colors';
import { axisFormatter } from '@/lib/format';
import { formatPointDate, formatPrice, formatSignedRatio, sourceLine } from '@/lib/market';
import { BlockCard } from '@/pages/market/blocks/block-card';

const RANGES: Range[] = ['1D', '1M', '6M', '1Y', '5Y', 'MAX'];
const TABLE_ROWS = 60;

function Tooltip({
  active,
  payload,
  currency,
  intraday
}: {
  active?: boolean;
  payload?: { payload: { at: string; value: number } }[];
  currency: string;
  intraday: boolean;
}) {
  const point = payload?.[0]?.payload;
  if (!active || !point) return null;
  return (
    <div className="rounded-lg border bg-background px-3 py-2 text-xs shadow-md">
      <p className="mb-1 font-medium">{formatPointDate(point.at, intraday)}</p>
      <p className="tabular-nums">{formatPrice(point.value, currency)}</p>
    </div>
  );
}

/** The price chart. 1D is intraday and follows the market while it is open; the other ranges are daily closes on the basis the page picked. */
export function PriceChart({
  instrumentKey,
  range,
  onRange,
  basis,
  currency,
  marketOpen
}: {
  instrumentKey: string;
  range: Range;
  onRange: (range: Range) => void;
  basis: Basis;
  currency: string;
  marketOpen: boolean;
}) {
  const history = useHistory(instrumentKey, range, basis, currency, marketOpen);
  const data = history.data;
  const points = data?.points ?? [];
  const intraday = range === '1D';
  const shown = data?.currency ?? currency;
  const first = points[0];
  const last = points[points.length - 1];
  const change = first && last && first.value > 0 ? last.value / first.value - 1 : null;
  const step = Math.max(1, Math.ceil(points.length / TABLE_ROWS));
  const unavailable = data && points.length === 0;

  return (
    <BlockCard
      title="Evolución del precio"
      info="El precio del activo en el periodo elegido. «1D» es el día de hoy minuto a minuto; el resto, cierres diarios. Con dividendos reinvertidos el precio se ajusta por los pagos."
      sourceText={data && points.length > 0 ? sourceLine(data.source, data.fetchedAt) : undefined}
    >
      <Segmented
        label="Periodo"
        value={range}
        options={RANGES.map((value) => ({ value, label: value }))}
        onChange={onRange}
      />
      <ErrorNotice error={history.error} />
      {history.isPending && <Skeleton className="h-64 w-full" />}
      {unavailable && (
        <p className="text-sm text-muted-foreground">
          {intraday
            ? 'Sin datos de hoy: el mercado no ha operado todavía o la fuente no tiene datos intradía.'
            : 'Sin datos: no hay histórico de precios para este activo.'}
        </p>
      )}
      {data && points.length > 0 && (
        <ChartFigure
          title="Precio"
          summary={
            first && last
              ? `Del ${formatPointDate(first.at, intraday)} al ${formatPointDate(last.at, intraday)} pasó de ${formatPrice(first.value, shown)} a ${formatPrice(last.value, shown)}${change === null ? '' : ` (${formatSignedRatio(change)})`}.`
              : ''
          }
          table={
            <DataTable
              caption={`Precio en ${shown}`}
              columns={[
                { key: 'at', header: intraday ? 'Hora' : 'Fecha' },
                { key: 'value', header: 'Precio', numeric: true }
              ]}
              rows={points
                .filter((_, index) => index % step === 0 || index === points.length - 1)
                .map((point) => ({ at: formatPointDate(point.at, intraday), value: formatPrice(point.value, shown) }))}
            />
          }
        >
          <ChartContainer config={{}} className="aspect-auto h-64 w-full">
            <LineChart data={points} margin={{ top: 8, right: 4, bottom: 0, left: 0 }}>
              <CartesianGrid vertical={false} strokeOpacity={0.4} />
              <XAxis
                dataKey="at"
                tickLine={false}
                axisLine={false}
                tickMargin={6}
                minTickGap={48}
                tickFormatter={(value: string) => formatPointDate(value, intraday)}
              />
              <YAxis
                tickLine={false}
                axisLine={false}
                width={52}
                domain={['auto', 'auto']}
                tickFormatter={axisFormatter(points.map((point) => point.value))}
              />
              <ChartTooltip content={<Tooltip currency={shown} intraday={intraday} />} />
              <Line dataKey="value" stroke={seriesVar(0)} strokeWidth={2} dot={false} isAnimationActive={false} />
            </LineChart>
          </ChartContainer>
        </ChartFigure>
      )}
      {data && points.length > 0 && (
        <p className="text-xs text-muted-foreground">
          {points.length} puntos · {shown}
          {data.originalCurrency &&
            data.originalCurrency !== shown &&
            ` (convertido desde ${data.originalCurrency} con los tipos diarios del BCE)`}
          {data.notice === 'fx-unavailable' && ' · Sin tipos de cambio: se muestra en la divisa original'}
          {range === '1D' && marketOpen && ' · Se actualiza cada minuto'}
        </p>
      )}
    </BlockCard>
  );
}
