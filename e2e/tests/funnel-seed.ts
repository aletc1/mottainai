import { randomUUID } from 'node:crypto';
import pg from 'pg';

// Two weekly funnel runs written straight into the throwaway end-to-end PostgreSQL, with invented companies. The real funnel needs a universe the fake sources do not have (thousands of companies with four
// years of accounts), and what the page shows does not depend on how a run was made: it reads the stored snapshot. The unit and integration tests run the real engine over a synthetic universe;
// this is the browser's view of the result. Nothing here is real, and `cleanUp` takes every row away so the specs that sort after this one find the database as they expect.

const CONNECTION = {
  host: 'localhost',
  port: 55433,
  user: 'postgres',
  password: 'e2e-only-throwaway',
  database: 'mottainai'
};

export interface SeedCompany {
  key: string;
  name: string;
  ticker: string;
  region: 'US' | 'Europe' | 'Japan';
  country: string;
  sector: string;
  /** `within` (the default), `above` or `below` the valuation range; `none` has no range (negative earnings). */
  position?: 'within' | 'above' | 'below' | 'none';
  checks?: [string, 'Ok' | 'Warn' | 'Alert'][];
}

export const COMPANIES: SeedCompany[] = [
  {
    key: 'foco-01',
    name: 'Alfa Salud',
    ticker: 'ALFS',
    region: 'Europe',
    country: 'ES',
    sector: 'health',
    checks: [
      ['price-vs-range', 'Ok'],
      ['quality-vs-sector', 'Ok'],
      ['fall-12m', 'Warn']
    ]
  },
  {
    key: 'foco-02',
    name: 'Beta Energía',
    ticker: 'BETE',
    region: 'US',
    country: 'US',
    sector: 'energy',
    checks: [
      ['net-debt-ebitda', 'Alert'],
      ['price-vs-range', 'Ok']
    ]
  },
  {
    key: 'foco-03',
    name: 'Gamma Software',
    ticker: 'GAMS',
    region: 'Europe',
    country: 'DE',
    sector: 'technology',
    checks: [['price-vs-range', 'Ok']]
  },
  {
    key: 'foco-04',
    name: 'Delta Industria',
    ticker: 'DELI',
    region: 'US',
    country: 'US',
    sector: 'industrials',
    position: 'above',
    checks: [
      ['fall-12m', 'Alert'],
      ['dilution', 'Warn']
    ]
  },
  {
    key: 'foco-05',
    name: 'Epsilon Pharma',
    ticker: 'EPSP',
    region: 'Europe',
    country: 'FR',
    sector: 'health',
    checks: [
      ['price-vs-range', 'Ok'],
      ['quality-vs-sector', 'Ok']
    ]
  },
  {
    key: 'foco-06',
    name: 'Zeta Redes',
    ticker: 'ZETR',
    region: 'US',
    country: 'US',
    sector: 'technology',
    position: 'below'
  },
  {
    key: 'foco-07',
    name: 'Eta Agua',
    ticker: 'ETAA',
    region: 'Europe',
    country: 'ES',
    sector: 'utilities',
    position: 'none'
  },
  { key: 'foco-08', name: 'Theta Acero', ticker: 'THEA', region: 'US', country: 'US', sector: 'materials' },
  { key: 'foco-09', name: 'Iota Bio', ticker: 'IOTB', region: 'Europe', country: 'NL', sector: 'health' },
  { key: 'foco-10', name: 'Kappa Datos', ticker: 'KAPD', region: 'US', country: 'US', sector: 'technology' },
  { key: 'foco-jp', name: 'Tokio Tabaco', ticker: 'TOKT', region: 'Japan', country: 'JP', sector: 'consumer_staples' }
];

/** The global order of each run (best first). Run two: Gamma leaves for its debt, Iota enters, and three companies swap places. */
const ORDER_ONE = ['foco-01', 'foco-02', 'foco-03', 'foco-04', 'foco-05', 'foco-06', 'foco-07', 'foco-08'];
const ORDER_TWO = ['foco-02', 'foco-01', 'foco-04', 'foco-09', 'foco-05', 'foco-06', 'foco-07', 'foco-08'];

export const RUN_ONE_AS_OF = '2026-12-07T05:00:00Z';
export const RUN_TWO_AS_OF = '2026-12-14T05:00:00Z';

interface Evaluation {
  key: string;
  stage: number;
  reason: 'Filter' | 'Data' | null;
  rule: string | null;
  value: string | null;
  rank: number | null;
}

function evaluations(
  order: string[],
  stopped: Record<string, [number, 'Filter' | 'Data', string, string | null]>
): Evaluation[] {
  const ranked = order.map<Evaluation>((key, index) => ({
    key,
    stage: 5,
    reason: null,
    rule: null,
    value: null,
    rank: index + 1
  }));
  const dropped = Object.entries(stopped).map<Evaluation>(([key, [stage, reason, rule, value]]) => ({
    key,
    stage,
    reason,
    rule,
    value,
    rank: null
  }));
  return [...ranked, ...dropped];
}

const RUN_ONE = evaluations(ORDER_ONE, {
  'foco-09': [2, 'Filter', 'dilution', '3.1 %'],
  'foco-10': [2, 'Data', 'free-cash-flow', '2 of 5 years']
});
const RUN_TWO = evaluations(ORDER_TWO, {
  'foco-03': [2, 'Filter', 'net-debt-ebitda', '4.1'],
  'foco-10': [2, 'Data', 'free-cash-flow', '2 of 5 years']
});

const byKey = (key: string) => COMPANIES.find((c) => c.key === key)!;

function valuation(company: SeedCompany, index: number) {
  if (company.position === 'none') return { reason: 'negative-eps', currency: 'EUR' };
  const price = 10 + index;
  const pessimistic = company.position === 'below' ? price * 1.1 : price * 0.8;
  const optimistic = company.position === 'above' ? price * 0.9 : price * 1.4;
  const scenario = (growth: number, value: number) => ({
    growth,
    exitPe: 12,
    epsAtEnd: 1.5,
    value: Math.round(value * 100) / 100
  });
  return {
    currency: 'EUR',
    eps: 1.2,
    epsBasis: 'reported',
    epsYears: 4,
    peSource: index % 2 === 0 ? 'own' : 'sector',
    pessimistic: scenario(0.02, pessimistic),
    base: scenario(0.07, (pessimistic + optimistic) / 2),
    optimistic: scenario(0.12, optimistic),
    price,
    priceReturn: 0.1,
    impliedReturn: 0.05 + index * 0.01,
    dividendYield: 0.02,
    position:
      company.position === 'above'
        ? 'aboveOptimistic'
        : company.position === 'below'
          ? 'belowPessimistic'
          : 'withinRange'
  };
}

const figure = (value: number, basis = 'reported') => ({
  value,
  fiscalYear: 2025,
  currency: 'EUR',
  source: 'yahoo-fundamentals',
  fetchedAt: '2026-12-10T00:00:00+00:00',
  basis
});

const metrics = (index: number) => ({
  figures: {
    operatingIncome: figure(120 + index),
    totalAssets: figure(1000),
    freeCashFlow: figure(80, 'operating-cash-flow-minus-capex'),
    ebitda: figure(150),
    netDebt: figure(60, 'total-debt-minus-cash'),
    eps: figure(1.2)
  },
  fcfByYear: [],
  fcfRule: '3/4',
  marketCap: 1_000_000_000,
  marketCapCurrency: 'EUR',
  marketCapAt: '2026-12-12T00:00:00+00:00',
  price: 10 + index,
  priceCurrency: 'EUR',
  priceAt: '2026-12-12T00:00:00+00:00',
  accountsCurrency: 'EUR'
});

const regionDates = (oldest: string, newest: string) => ({ Europe: { oldest, newest }, US: { oldest, newest } });

/** The list of a scope at a run: the ranked companies of the scope in global order, numbered again (no company of a sector is capped out: there are never more than five). */
function list(order: string[], scope: string) {
  const members = order.filter((key) => scope === 'global' || byKey(key).region === scope.replace('region:', ''));
  return new Map(members.map((key, index) => [key, index + 1]));
}

interface Change {
  scope: string;
  key: string;
  change: 'Entered' | 'Exited' | 'Moved';
  previousRank: number | null;
  newRank: number | null;
  newStage: number | null;
  reason: 'Score' | 'Filter' | 'Data';
  detail: string | null;
}

function changes(before: string[] | null, after: string[], evals: Evaluation[]): Change[] {
  const result: Change[] = [];
  for (const scope of ['global', 'region:Europe', 'region:US']) {
    const now = list(after, scope);
    const then = before ? list(before, scope) : new Map<string, number>();
    for (const [key, rank] of now) {
      const previous = then.get(key) ?? null;
      if (previous === null)
        result.push({
          scope,
          key,
          change: 'Entered',
          previousRank: null,
          newRank: rank,
          newStage: null,
          reason: 'Score',
          detail: null
        });
      else if (previous !== rank)
        result.push({
          scope,
          key,
          change: 'Moved',
          previousRank: previous,
          newRank: rank,
          newStage: null,
          reason: 'Score',
          detail: null
        });
    }
    for (const [key, previous] of then) {
      if (now.has(key)) continue;
      const stopped = evals.find((e) => e.key === key && e.stage < 5);
      result.push({
        scope,
        key,
        change: 'Exited',
        previousRank: previous,
        newRank: null,
        newStage: stopped?.stage ?? null,
        reason: stopped?.reason ?? 'Score',
        detail: stopped?.rule ?? 'left-scope'
      });
    }
  }
  return result;
}

export interface Seeded {
  runOne: string;
  runTwo: string;
}

async function run(client: pg.Client, text: string, values: unknown[] = []) {
  return client.query(text, values);
}

export async function seedFunnel(): Promise<Seeded> {
  const client = new pg.Client(CONNECTION);
  await client.connect();
  try {
    await client.query('begin');
    const ids = new Map<string, string>();
    for (const company of COMPANIES) {
      const id = randomUUID();
      ids.set(company.key, id);
      await run(
        client,
        `insert into market_instruments (id, key, name, asset_class, asset_class_origin, display_ticker, country, region, search_text, derivatives, is_active, created_at, updated_at)
         values ($1, $2, $3, 'Stock', 'Rule', $4, $5, $6, $7, '{}', true, now(), now())`,
        [
          id,
          company.key,
          company.name,
          company.ticker,
          company.country,
          company.region,
          `${company.name} ${company.ticker}`.toLowerCase()
        ]
      );
      await run(
        client,
        `insert into instrument_classifications (instrument_id, sector_key, origin, classified_at) values ($1, $2, 'Yahoo', now())`,
        [id, company.sector]
      );
      for (const [checkKey, level] of company.checks ?? []) {
        await run(
          client,
          `insert into instrument_checks (instrument_id, check_key, level, detail, params_version, as_of, computed_at) values ($1, $2, $3, '{}', 1, now(), now())`,
          [id, checkKey, level]
        );
      }
    }

    const paramsOne = { regions: ['US', 'Europe'] };
    const runs = [
      {
        id: randomUUID(),
        asOf: RUN_ONE_AS_OF,
        previous: null as string | null,
        evals: RUN_ONE,
        order: ORDER_ONE,
        before: null as string[] | null,
        dates: regionDates('2026-12-01T00:00:00Z', '2026-12-06T00:00:00Z')
      },
      {
        id: randomUUID(),
        asOf: RUN_TWO_AS_OF,
        previous: null as string | null,
        evals: RUN_TWO,
        order: ORDER_TWO,
        before: ORDER_ONE,
        dates: regionDates('2026-12-08T00:00:00Z', '2026-12-13T00:00:00Z')
      }
    ];
    runs[1].previous = runs[0].id;

    for (const r of runs) {
      await run(
        client,
        `insert into funnel_runs (id, refresh_run_id, as_of, previous_run_id, params_hash, params_version, params, fundamentals_as_of, prices_as_of, counts, evaluated, scored, started_at, finished_at, duration_ms)
         values ($1, $2, $3, $4, 'e2eparams0000001', 1, $5, $6, $6, '{"stages":{},"dropped":{}}', $7, $8, $3, $3, 1000)`,
        [
          r.id,
          randomUUID(),
          r.asOf,
          r.previous,
          JSON.stringify(paramsOne),
          JSON.stringify(r.dates),
          r.evals.length,
          r.order.length
        ]
      );
      for (const e of r.evals) {
        const company = byKey(e.key);
        const index = COMPANIES.indexOf(company);
        const scored = e.stage === 5;
        const rank = e.rank ?? 0;
        await run(
          client,
          `insert into funnel_evaluations (run_id, instrument_id, region, country, sector_key, classification_origin, stage, reason, failed_rule, failed_value,
             quality, fcf_yield, ev_ebitda, net_debt_ebitda, share_growth, pe, quality_pct, fcf_yield_pct, ev_ebitda_pct, price_pct, score, peer_level, global_rank, valuation)
           values ($1, $2, $3, $4, $5, 'Yahoo', $6, $7, $8, $9, $10, $11, $12, $13, $14, $15, $16, $17, $18, $19, $20, $21, $22, $23)`,
          [
            r.id,
            ids.get(e.key),
            company.region,
            company.country,
            company.sector,
            e.stage,
            e.reason,
            e.rule,
            e.value,
            0.12,
            0.06,
            9.5,
            1.2,
            0.004,
            14.2,
            scored ? 95 - rank * 3 : null,
            scored ? 70 : null,
            scored ? 65 : null,
            scored ? 80 - rank * 2 : null,
            scored ? 90 - rank * 3 : null,
            scored ? 'sector' : null,
            e.rank,
            JSON.stringify(valuation(company, index))
          ]
        );
        await run(client, `insert into funnel_metrics (run_id, instrument_id, metrics) values ($1, $2, $3)`, [
          r.id,
          ids.get(e.key),
          JSON.stringify(metrics(index))
        ]);
      }
      for (const c of changes(r.before, r.order, r.evals)) {
        await run(
          client,
          `insert into focus_changes (run_id, scope, instrument_id, change, previous_rank, new_rank, new_stage, reason, reason_detail) values ($1, $2, $3, $4, $5, $6, $7, $8, $9)`,
          [r.id, c.scope, ids.get(c.key), c.change, c.previousRank, c.newRank, c.newStage, c.reason, c.detail]
        );
      }
    }
    await client.query('commit');
    return { runOne: runs[0].id, runTwo: runs[1].id };
  } catch (error) {
    await client.query('rollback');
    throw error;
  } finally {
    await client.end();
  }
}

/** Takes away everything the seed wrote, and whatever opening the pages of the invented companies stored about them (quotes, history, symbols): the other specs find the database as they expect. */
export async function cleanUp(): Promise<void> {
  const client = new pg.Client(CONNECTION);
  await client.connect();
  try {
    await client.query('begin');
    const instruments = (await client.query(`select id from market_instruments where key like 'foco-%'`)).rows.map(
      (row) => row.id as string
    );
    if (instruments.length > 0) {
      const runs = (
        await client.query(`select distinct run_id from funnel_evaluations where instrument_id = any($1)`, [
          instruments
        ])
      ).rows.map((row) => row.run_id as string);
      for (const table of ['focus_changes', 'funnel_metrics', 'funnel_evaluations']) {
        await client.query(`delete from ${table} where run_id = any($1)`, [runs]);
      }
      await client.query(`update funnel_runs set previous_run_id = null where id = any($1)`, [runs]);
      await client.query(`delete from funnel_runs where id = any($1)`, [runs]);
      const references = await client.query(
        `select tc.table_name, kcu.column_name
           from information_schema.table_constraints tc
           join information_schema.key_column_usage kcu on kcu.constraint_name = tc.constraint_name and kcu.table_schema = tc.table_schema
           join information_schema.constraint_column_usage ccu on ccu.constraint_name = tc.constraint_name and ccu.table_schema = tc.table_schema
          where tc.constraint_type = 'FOREIGN KEY' and ccu.table_name = 'market_instruments' and tc.table_schema = 'public' and tc.table_name <> 'market_instruments'`
      );
      for (const { table_name: table, column_name: column } of references.rows) {
        await client.query(`delete from "${table}" where "${column}" = any($1)`, [instruments]);
      }
      await client.query(`delete from market_instruments where id = any($1)`, [instruments]);
    }
    await client.query('commit');
  } catch (error) {
    await client.query('rollback');
    throw error;
  } finally {
    await client.end();
  }
}
