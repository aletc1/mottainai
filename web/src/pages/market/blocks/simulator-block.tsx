import { useEffect, useState } from 'react';
import { CartesianGrid, Line, LineChart, XAxis, YAxis } from 'recharts';
import { ChartFigure, LegendItem } from '@/components/dashboard/chart-figure';
import { DataTable } from '@/components/dashboard/data-table';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { ChartContainer, ChartTooltip } from '@/components/ui/chart';
import { useSimulation, type Basis } from '@/hooks/data/market';
import { NEUTRAL_COLOR, seriesVar } from '@/lib/colors';
import { axisFormatter, formatMoney, formatMonth, formatDate } from '@/lib/format';
import { formatPointDate } from '@/lib/market';
import { BlockCard } from '@/pages/market/blocks/block-card';

const TABLE_ROWS = 24;

/** A number typed by a person: empty or invalid is zero, never NaN in a request. */
function amount(text: string, max: number): number {
  const value = Number(text.replace(',', '.'));
  return Number.isFinite(value) && value >= 0 ? Math.min(value, max) : 0;
}

function useDebounced<T>(value: T, delay = 300): T {
  const [debounced, setDebounced] = useState(value);
  useEffect(() => {
    const handle = setTimeout(() => setDebounced(value), delay);
    return () => clearTimeout(handle);
  }, [value, delay]);
  return debounced;
}

/** "¿Cuánto tendrías hoy?": what a regular saving and the same total invested at once would be worth now. Real history, not a forecast. */
export function SimulatorBlock({
  instrumentKey,
  basis,
  currency,
  cannotBeBought
}: {
  instrumentKey: string;
  basis: Basis;
  currency: string;
  cannotBeBought: boolean;
}) {
  const [initial, setInitial] = useState('1000');
  const [monthly, setMonthly] = useState('200');
  const [years, setYears] = useState(5);
  const query = useDebounced({ initial: amount(initial, 10_000_000), monthly: amount(monthly, 1_000_000), years });
  const noMoney = query.initial + query.monthly === 0;
  const simulation = useSimulation(instrumentKey, query.initial, query.monthly, query.years, basis, currency);
  const data = noMoney ? undefined : simulation.data;
  const shown = data?.currency ?? currency;
  const result = data?.result;
  const step = result ? Math.max(1, Math.ceil(result.points.length / TABLE_ROWS)) : 1;

  return (
    <BlockCard
      title="¿Cuánto tendrías hoy?"
      info="Simula con datos reales del pasado: qué valdría hoy lo que habrías ahorrado cada mes, y qué valdría lo mismo invertido de golpe al principio. No es una previsión ni una promesa."
      sourceText="Calculado con el histórico de precios"
    >
      {cannotBeBought && (
        <p className="rounded-lg bg-muted px-3 py-2 text-sm">
          Un índice no se puede comprar directamente: la simulación sirve de referencia de cómo se ha movido el mercado.
        </p>
      )}
      <div className="grid gap-4 sm:grid-cols-3">
        <div className="space-y-1.5">
          <Label htmlFor="sim-initial">Importe inicial ({shown})</Label>
          <Input
            id="sim-initial"
            inputMode="decimal"
            value={initial}
            onChange={(event) => setInitial(event.target.value)}
          />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="sim-monthly">Aportación mensual ({shown})</Label>
          <Input
            id="sim-monthly"
            inputMode="decimal"
            value={monthly}
            onChange={(event) => setMonthly(event.target.value)}
          />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="sim-years">Años: {years}</Label>
          <input
            id="sim-years"
            type="range"
            min={1}
            max={10}
            step={1}
            value={years}
            onChange={(event) => setYears(Number(event.target.value))}
            className="w-full"
          />
        </div>
      </div>

      {noMoney && <p className="text-sm text-muted-foreground">Indica un importe inicial o una aportación mensual.</p>}
      {!noMoney && simulation.error && (
        <p className="text-sm text-muted-foreground">
          Sin datos: este activo no tiene histórico suficiente para simular.
        </p>
      )}

      {result && (
        <>
          <p className="text-sm text-muted-foreground">
            Desde {formatMonth(result.startMonth.slice(0, 7))}
            {result.truncated && ' (el histórico es más corto de lo pedido, así que empieza más tarde)'}:{' '}
            {result.months} aportaciones mensuales.
          </p>
          <dl className="grid gap-3 sm:grid-cols-3">
            <div className="rounded-lg border p-3">
              <dt className="text-xs text-muted-foreground">Habrías aportado</dt>
              <dd className="text-xl font-semibold tabular-nums">{formatMoney(result.contributed, shown)}</dd>
            </div>
            <div className="rounded-lg border p-3">
              <dt className="text-xs text-muted-foreground">Hoy, aportando cada mes</dt>
              <dd className="text-xl font-semibold tabular-nums">{formatMoney(result.todayMonthly, shown)}</dd>
            </div>
            <div className="rounded-lg border p-3">
              <dt className="text-xs text-muted-foreground">Hoy, todo de golpe al principio</dt>
              <dd className="text-xl font-semibold tabular-nums">{formatMoney(result.todayLumpSum, shown)}</dd>
            </div>
          </dl>
          <ChartFigure
            title="Valor a lo largo del tiempo"
            summary={`Con ${formatMoney(result.contributed, shown)} aportados, el ahorro mensual valdría hoy ${formatMoney(result.todayMonthly, shown)} y la inversión de golpe ${formatMoney(result.todayLumpSum, shown)}.`}
            legend={
              <>
                <LegendItem color={NEUTRAL_COLOR} label="Aportado" dashed />
                <LegendItem color={seriesVar(0)} label="Ahorro mensual" />
                <LegendItem color={seriesVar(1)} label="Todo de golpe" />
              </>
            }
            table={
              <DataTable
                caption={`Valor de la simulación en ${shown}`}
                columns={[
                  { key: 'date', header: 'Fecha' },
                  { key: 'contributed', header: 'Aportado', numeric: true },
                  { key: 'monthly', header: 'Ahorro mensual', numeric: true },
                  { key: 'lump', header: 'Todo de golpe', numeric: true }
                ]}
                rows={result.points
                  .filter((_, index) => index % step === 0 || index === result.points.length - 1)
                  .map((point) => ({
                    date: formatDate(point.date),
                    contributed: formatMoney(point.contributed, shown),
                    monthly: formatMoney(point.monthly, shown),
                    lump: formatMoney(point.lumpSum, shown)
                  }))}
              />
            }
          >
            <ChartContainer config={{}} className="aspect-auto h-64 w-full">
              <LineChart data={result.points} margin={{ top: 8, right: 4, bottom: 0, left: 0 }}>
                <CartesianGrid vertical={false} strokeOpacity={0.4} />
                <XAxis
                  dataKey="date"
                  tickLine={false}
                  axisLine={false}
                  tickMargin={6}
                  minTickGap={48}
                  tickFormatter={(value: string) => formatPointDate(`${value}T00:00:00Z`)}
                />
                <YAxis
                  tickLine={false}
                  axisLine={false}
                  width={52}
                  tickFormatter={axisFormatter(result.points.flatMap((p) => [p.contributed, p.monthly, p.lumpSum]))}
                />
                <ChartTooltip
                  content={({ active, payload }) => {
                    const point = payload?.[0]?.payload as (typeof result.points)[number] | undefined;
                    if (!active || !point) return null;
                    return (
                      <div className="rounded-lg border bg-background px-3 py-2 text-xs shadow-md">
                        <p className="mb-1 font-medium">{formatDate(point.date)}</p>
                        <p>Aportado {formatMoney(point.contributed, shown)}</p>
                        <p>Ahorro mensual {formatMoney(point.monthly, shown)}</p>
                        <p>Todo de golpe {formatMoney(point.lumpSum, shown)}</p>
                      </div>
                    );
                  }}
                />
                <Line
                  dataKey="contributed"
                  stroke={NEUTRAL_COLOR}
                  strokeWidth={2}
                  strokeDasharray="5 4"
                  dot={false}
                  isAnimationActive={false}
                />
                <Line dataKey="monthly" stroke={seriesVar(0)} strokeWidth={2} dot={false} isAnimationActive={false} />
                <Line dataKey="lumpSum" stroke={seriesVar(1)} strokeWidth={2} dot={false} isAnimationActive={false} />
              </LineChart>
            </ChartContainer>
          </ChartFigure>
        </>
      )}
    </BlockCard>
  );
}
