// A fake of every market data source for the end-to-end tests: Yahoo (cookie, crumb, quotes, charts, quote summary), Finnhub, the ECB, OpenFIGI, the Xetra
// and Frankfurt instruments CSVs, Wikidata and Wikipedia, all on one local port under one path prefix each. Everything is INVENTED: the instruments are made up, the prices
// are a deterministic random walk seeded by the symbol, and nothing here was copied from a real source (the repository is public).
//
// GET /__calls returns how many requests each source received, so a spec can prove that a page did not ask a source it must not ask.
import { createServer } from 'node:http';
import { deflateRawSync } from 'node:zlib';

const port = Number(process.env.FAKE_MARKET_PORT ?? 5383);

// The Xetra "All tradable instruments" CSV (type: CS stock, ETF, ETC, ETN). Mnemonics become the ticker of the Xetra listing the fake OpenFIGI hands out.
const instruments = [
  ['Active', 'Active', 'ALFA ENERGIA SA', 'XX0000000001', '1', '11', 'A00001', 'ALF', 'XETR', 'EUR', 'CS'],
  ['Active', 'Active', 'BETA SOFTWARE AG', 'XX0000000002', '2', '12', 'A00002', 'BET', 'XETR', 'EUR', 'CS'],
  ['Active', 'Active', 'GAMMA FARMA NV', 'XX0000000003', '3', '13', 'A00003', 'GAM', 'XETR', 'EUR', 'CS'],
  ['Active', 'Active', 'DELTA BANCO SA', 'XX0000000004', '4', '14', 'A00004', 'DEL', 'XETR', 'EUR', 'CS'],
  ['Active', 'Active', 'MUNDO GLOBAL UCITS ETF DIST', 'XX0000000005', '5', '15', 'A00005', 'MUN', 'XETR', 'EUR', 'ETF'],
  ['Active', 'Active', 'MUNDO GLOBAL UCITS ETF ACC', 'XX0000000006', '6', '16', 'A00006', 'MUA', 'XETR', 'EUR', 'ETF'],
  ['Active', 'Active', 'EUROPA TECNOLOGIA UCITS ETF', 'XX0000000007', '7', '17', 'A00007', 'EUT', 'XETR', 'EUR', 'ETF'],
  ['Active', 'Active', 'ORO FISICO ETC', 'XX0000000008', '8', '18', 'A00008', 'ORO', 'XETR', 'EUR', 'ETC'],
  ['Active', 'Active', 'NOTA ESTRUCTURADA ETN', 'XX0000000009', '9', '19', 'A00009', 'NOT', 'XETR', 'EUR', 'ETN'],
  ['Active', 'Active', 'EPSILON RETAIL INC', 'XX0000000010', '10', '20', 'A00010', 'EPS', 'XETR', 'EUR', 'CS']
];
const csv = [
  'Date Last Update;09.01.2026',
  'Product Status;Instrument Status;Instrument;ISIN;Product ID;Instrument ID;WKN;Mnemonic;MIC Code;Currency;Instrument Type',
  ...instruments.map((row) => row.join(';'))
].join('\n');
// Börse Frankfurt's file: the same layout with two more columns. It repeats an Xetra stock under another name (Xetra's row must win), adds a stock only Frankfurt lists
// (a Tokyo share, as the real one does) and a bond, which the catalogue never takes.
const frankfurtCsv = [
  'Market:;XFRA',
  'Date Last Update:;09.01.2026',
  'Product Status;Instrument Status;Instrument;ISIN;Product ID;Instrument ID;WKN;Mnemonic;MIC Code;Currency;Instrument Type;Primary Market MIC Code',
  'Active;Active;ALFA ENERGIA SA (FRANKFURT ROW);XX0000000001;1;11;A00001;ALF;XFRA;EUR;CS;XMAD',
  'Active;Active;ZETA TOBACO TOKYO KK;XX0000000011;21;21;A00011;ZET;XFRA;EUR;CS;XTKS',
  'Active;Active;ZETA 4 PCT 2030 BOND;XX0000000012;22;22;A00012;ZB4;XFRA;EUR;BOND;XFRA',
  // INV-5: a US company (primary market Nasdaq) the fake SEC knows by its ticker, so the SEC run links it and its accounts come from the SEC, not from Yahoo.
  'Active;Active;ACME ROBOTICS CORP;US0000000099;23;23;A00099;ACM;XFRA;EUR;CS;XNAS'
].join('\n');
const byIsin = new Map(instruments.map((row) => [row[3], { name: row[2], ticker: row[7] }]));
// The stocks that pay dividends in the fake; the ETFs "ACC" and the rest do not.
const paysDividends = new Set(['ALF.DE', 'GAM.DE', 'DEL.DE', 'MUN.DE']);


// INV-5: a fake SEC. One invented company (ACME, CIK 1999001, Nasdaq) with five fiscal years of annual figures in the SEC's own concepts, its tickers entry, its submissions record, a bulk
// companyfacts zip served with Range (the app reads it in blocks, never whole) and a tiny 10-K whose three items are long enough to be cut. Dates follow the clock so the company is always
// "recent". Nothing here is a real filing.
const secCik = '1999001';
const secYears = Array.from({ length: 5 }, (_, i) => new Date().getUTCFullYear() - 5 + i);
const secFiled = (year) => `${year + 1}-02-20`;
const secAccession = (year) => `0001999001-${String(year + 1).slice(2)}-000001`;
const secFact = (year, val, unit = 'USD', instant = false) => ({
  ...(instant ? {} : { start: `${year}-01-01` }),
  end: `${year}-12-31`,
  val,
  accn: secAccession(year),
  fy: year,
  fp: 'FY',
  form: '10-K',
  filed: secFiled(year)
});
const secConcept = (build, unit = 'USD', instant = false) => ({ units: { [unit]: secYears.map((year, i) => secFact(year, build(i), unit, instant)) } });
const secFacts = JSON.stringify({
  cik: Number(secCik),
  entityName: 'ACME ROBOTICS CORP',
  facts: {
    'us-gaap': {
      Revenues: secConcept((i) => 1_000_000_000 + i * 100_000_000),
      OperatingIncomeLoss: secConcept((i) => 200_000_000 + i * 10_000_000),
      NetIncomeLoss: secConcept((i) => 150_000_000 + i * 8_000_000),
      Assets: secConcept((i) => 3_000_000_000 + i * 150_000_000, 'USD', true),
      EarningsPerShareDiluted: secConcept((i) => 3 + i * 0.25, 'USD/shares')
    }
  }
});
const secSubmission = JSON.stringify({
  cik: secCik.padStart(10, '0'),
  name: 'ACME ROBOTICS CORP',
  sic: '3569',
  entityType: 'operating',
  tickers: ['ACM'],
  exchanges: ['Nasdaq'],
  filings: {
    recent: {
      accessionNumber: secYears.map(secAccession).reverse(),
      form: secYears.map(() => '10-K'),
      filingDate: secYears.map(secFiled).reverse(),
      reportDate: secYears.map((y) => `${y}-12-31`).reverse(),
      primaryDocument: secYears.map(() => 'acme-10k.htm')
    }
  }
});
const secTickers = JSON.stringify({ fields: ['cik', 'name', 'ticker', 'exchange'], data: [[Number(secCik), 'ACME ROBOTICS CORP', 'ACM', 'Nasdaq']] });
const secLongText = (sentence) => Array.from({ length: 40 }, () => sentence).join('\n');
const secTenK = `<html><body>
<p>Item 1. Business</p><p>Contents only.</p>
<p>Item 1. Business</p><p>${secLongText('ACME builds invented robots for invented factories.')}</p>
<p>Item 1A. Risk Factors</p><p>${secLongText('An invented supplier could fail to deliver an invented part.')}</p>
<p>Item 2. Properties</p><p>None.</p>
<p>Item 7. Management's Discussion and Analysis</p><p>${secLongText('Invented revenue grew by an invented amount.')}</p>
<p>Item 8. Financial Statements</p><p>None.</p></body></html>`;

const crcTable = Array.from({ length: 256 }, (_, n) => {
  let c = n;
  for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
  return c >>> 0;
});
const crc32 = (buffer) => {
  let c = 0xffffffff;
  for (const byte of buffer) c = crcTable[(c ^ byte) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
};
/** A one-entry zip (deflate), the shape of the SEC's companyfacts.zip: CIK##########.json. */
function zipOf(name, content) {
  const data = Buffer.from(content);
  const packed = deflateRawSync(data);
  const nameBytes = Buffer.from(name);
  const crc = crc32(data);
  const local = Buffer.alloc(30);
  local.writeUInt32LE(0x04034b50, 0);
  local.writeUInt16LE(20, 4);
  local.writeUInt16LE(8, 8);
  local.writeUInt32LE(crc, 14);
  local.writeUInt32LE(packed.length, 18);
  local.writeUInt32LE(data.length, 22);
  local.writeUInt16LE(nameBytes.length, 26);
  const central = Buffer.alloc(46);
  central.writeUInt32LE(0x02014b50, 0);
  central.writeUInt16LE(20, 4);
  central.writeUInt16LE(20, 6);
  central.writeUInt16LE(8, 10);
  central.writeUInt32LE(crc, 16);
  central.writeUInt32LE(packed.length, 20);
  central.writeUInt32LE(data.length, 24);
  central.writeUInt16LE(nameBytes.length, 28);
  const offset = local.length + nameBytes.length + packed.length;
  const end = Buffer.alloc(22);
  end.writeUInt32LE(0x06054b50, 0);
  end.writeUInt16LE(1, 8);
  end.writeUInt16LE(1, 10);
  end.writeUInt32LE(central.length + nameBytes.length, 12);
  end.writeUInt32LE(offset, 16);
  return Buffer.concat([local, nameBytes, packed, central, nameBytes, end]);
}
const secZip = zipOf(`CIK${secCik.padStart(10, '0')}.json`, secFacts);

/** Serves a buffer with Range support, as the SEC's archive does. */
function sendRanged(request, response, body, type) {
  const range = /^bytes=(\d+)-(\d*)$/.exec(request.headers.range ?? '');
  if (!range) {
    response.writeHead(200, { 'content-type': type, 'content-length': body.length, 'accept-ranges': 'bytes' });
    return response.end(body);
  }
  const start = Number(range[1]);
  const finish = Math.min(range[2] === '' ? body.length - 1 : Number(range[2]), body.length - 1);
  response.writeHead(206, { 'content-type': type, 'content-range': `bytes ${start}-${finish}/${body.length}`, 'content-length': finish - start + 1, 'accept-ranges': 'bytes' });
  response.end(body.subarray(start, finish + 1));
}

// INV-5 part B: a fake European register (filings.xbrl.org): one invented Spanish company with two annual reports of two years each (so three fiscal years), in the register's JSON:API index and xBRL-JSON.
// The dates follow the clock so the reports are always in the past and in order. Nothing here is a real report.
const esefLei = 'AAAAAAAAAAAAAAAAAA42';
const esefPublished2 = new Date(Date.now() - 30 * 864e5);
const esefP2 = esefPublished2.getUTCFullYear() - 1;
const esefP1 = esefP2 - 1;
const stamp = (date, time = '00:00:00') => `${date.toISOString().slice(0, 10)} ${time}`;
const esefReports = [
  { id: '90001', period: esefP1, published: new Date(`${esefP2}-03-01T00:00:00Z`), years: [[esefP1, 800], [esefP1 - 1, 700]] },
  { id: '90002', period: esefP2, published: esefPublished2, years: [[esefP2, 900], [esefP1, 800]] }
].map((r) => ({ ...r, added: new Date(r.published.getTime() + 5 * 864e5), path: `/${esefLei}/${r.period}-12-31/ESEF/ES/0/${esefLei}-${r.period}-12-31-1-es` }));
const esefFact = (n, concept, period, unit, value) => [`f-${n}`, { value, decimals: -3, dimensions: { concept, entity: `scheme:${esefLei}`, period, ...(unit ? { unit } : {}) } }];
function esefReportJson(report) {
  const facts = [];
  let n = 0;
  for (const [year, revenue] of report.years) {
    const flow = `${year}-01-01T00:00:00/${year + 1}-01-01T00:00:00`;
    facts.push(esefFact(n++, 'ifrs-full:Revenue', flow, 'iso4217:EUR', String(revenue * 1e6)));
    facts.push(esefFact(n++, 'ifrs-full:ProfitLoss', flow, 'iso4217:EUR', String(revenue * 1e5)));
    facts.push(esefFact(n++, 'ifrs-full:Assets', `${year + 1}-01-01T00:00:00`, 'iso4217:EUR', String(revenue * 4e6)));
  }
  const latest = report.years[0][0];
  facts.push([`f-${n++}`, { value: `<div><p>Two invented segments sell invented things.</p></div>`, dimensions: { concept: 'ifrs-full:DisclosureOfEntitysReportableSegmentsExplanatory', entity: `scheme:${esefLei}`, period: `${latest}-01-01T00:00:00/${latest + 1}-01-01T00:00:00`, language: 'es' } }]);
  return JSON.stringify({ documentInfo: { documentType: 'https://xbrl.org/2021/xbrl-json' }, facts: Object.fromEntries(facts) });
}
function esefIndex(url) {
  let since = null;
  try {
    const filter = JSON.parse(url.searchParams.get('filter') ?? '[]');
    const clause = filter.find((c) => c.name === 'date_added' && c.op === 'ge');
    since = clause ? new Date(`${clause.val.replace(' ', 'T')}Z`) : null;
  } catch {
    since = null;
  }
  const rows = esefReports.filter((r) => !since || r.added >= since).sort((a, b) => a.added - b.added);
  return {
    data: rows.map((r) => ({
      type: 'filing', id: r.id,
      attributes: {
        period_end: `${r.period}-12-31`, country: 'ES', date_added: stamp(r.added, '10:00:00.000000'), published: stamp(r.published),
        json_url: `${r.path}.json`, report_url: `${r.path}.html`
      },
      relationships: { entity: { data: { type: 'entity', id: 'e1' } } }
    })),
    included: [{ type: 'entity', id: 'e1', attributes: { identifier: esefLei, name: 'GAMMA FARMA NV' } }],
    meta: { count: esefReports.length }
  };
}

const counts = {};
const count = (source) => (counts[source] = (counts[source] ?? 0) + 1);

function send(response, status, body, type = 'application/json') {
  response.writeHead(status, { 'content-type': type, 'cache-control': 'no-store' });
  response.end(typeof body === 'string' ? body : JSON.stringify(body));
}

/** A small deterministic generator: the same symbol always gets the same walk. */
function random(seed) {
  let state = [...seed].reduce((h, c) => (Math.imul(h, 31) + c.charCodeAt(0)) >>> 0, 7) || 1;
  return () => {
    state ^= state << 13;
    state >>>= 0;
    state ^= state >>> 17;
    state ^= state << 5;
    state >>>= 0;
    return state / 4294967296;
  };
}

const currencyOf = (symbol) =>
  /\.(DE|MC|PA|AS|MI)$/.test(symbol) || /-EUR$/.test(symbol) || symbol === '^GDAXI' || symbol === '^IBEX'
    ? 'EUR'
    : 'USD';

/** The latest weekday on or before today (UTC): the last bar of the series. */
function lastWeekday() {
  const day = new Date();
  day.setUTCHours(7, 0, 0, 0);
  while ([0, 6].includes(day.getUTCDay())) day.setUTCDate(day.getUTCDate() - 1);
  return day;
}

/** About 6 years of business days, oldest first. */
function series(symbol) {
  const next = random(symbol);
  const last = lastWeekday();
  const days = [];
  for (let day = new Date(last); days.length < 1600; day.setUTCDate(day.getUTCDate() - 1)) {
    if (![0, 6].includes(day.getUTCDay())) days.push(new Date(day));
  }
  days.reverse();
  let price = 40 + next() * 160;
  return days.map((day, i) => {
    const open = price;
    price = Math.max(1, price * (1 + (next() - 0.47) * 0.03));
    const spread = price * 0.01;
    // The adjusted close drifts up to the raw close: dividends reinvested.
    const adjustment = 0.8 + 0.2 * (i / (days.length - 1));
    return {
      at: Math.floor(day.getTime() / 1000),
      open,
      high: Math.max(open, price) + spread,
      low: Math.min(open, price) - spread,
      close: price,
      adj: price * adjustment,
      volume: 1000 + Math.floor(next() * 9000)
    };
  });
}

const round = (value) => Math.round(value * 10000) / 10000;

// The figures of the fake accounts, by Yahoo's annual type name: a base amount (euros, or a count for shares) that grows 10 % a year. The operating income and the free cash flow are left out
// so the page shows "No data" for a figure the source did not give, as the real one does for some.
const accountBases = {
  annualTotalRevenue: 1_200_000_000,
  annualNetIncome: 120_000_000,
  annualNetDebt: 300_000_000,
  annualDilutedAverageShares: 20_000_000
};

function fundamentalsSeries(symbol, types) {
  if (!/^(ALF|BET|GAM|DEL)\.DE$/.test(symbol)) {
    return { timeseries: { result: null, error: { code: 'Not Found', description: 'No fundamentals data found' } } };
  }
  const next = random(symbol);
  const scale = 0.5 + next();
  const result = types.map((type) => {
    const base = accountBases[type];
    const entries = base === undefined
      ? []
      : [2022, 2023, 2024, 2025].map((year, i) => ({
          dataId: 1,
          asOfDate: `${year}-12-31`,
          periodType: '12M',
          currencyCode: 'EUR',
          reportedValue: { raw: Math.round(base * scale * 1.1 ** i), fmt: '' }
        }));
    return { meta: { symbol: [symbol], type: [type] }, timestamp: [1, 2, 3, 4], [type]: entries };
  });
  return { timeseries: { result, error: null } };
}

function chart(symbol, url) {
  const currency = currencyOf(symbol);
  const base = {
    currency,
    symbol,
    exchangeName: 'GER',
    fullExchangeName: 'XETRA',
    instrumentType: 'EQUITY',
    gmtoffset: 0
  };
  if (url.searchParams.get('interval') === '1m') {
    // Intraday: the last 30 minutes of a weekday, none at the weekend.
    const now = Math.floor(Date.now() / 60000) * 60;
    const open = ![0, 6].includes(new Date().getUTCDay());
    const stamps = open ? Array.from({ length: 30 }, (_, i) => now - (29 - i) * 60) : [];
    const next = random(`${symbol}-1m`);
    let price = series(symbol).at(-1).close;
    const closes = stamps.map(() => round((price *= 1 + (next() - 0.5) * 0.002)));
    return {
      chart: {
        result: [
          {
            meta: { ...base, dataGranularity: '1m' },
            timestamp: stamps,
            indicators: {
              quote: [{ open: closes, high: closes, low: closes, close: closes, volume: stamps.map(() => 100) }]
            }
          }
        ],
        error: null
      }
    };
  }
  const bars = series(symbol);
  const dividends = {};
  if (paysDividends.has(symbol)) {
    for (let i = 60; i < bars.length; i += 63)
      dividends[bars[i].at] = { amount: round(bars[i].close * 0.008), date: bars[i].at };
  }
  return {
    chart: {
      result: [
        {
          meta: { ...base, regularMarketPrice: bars.at(-1).close, dataGranularity: '1d' },
          timestamp: bars.map((b) => b.at),
          events: Object.keys(dividends).length > 0 ? { dividends } : undefined,
          indicators: {
            quote: [
              {
                open: bars.map((b) => round(b.open)),
                high: bars.map((b) => round(b.high)),
                low: bars.map((b) => round(b.low)),
                close: bars.map((b) => round(b.close)),
                volume: bars.map((b) => b.volume)
              }
            ],
            adjclose: [{ adjclose: bars.map((b) => round(b.adj)) }]
          }
        }
      ],
      error: null
    }
  };
}

function quote(symbol) {
  const bars = series(symbol);
  const last = bars.at(-1);
  const previous = bars.at(-2);
  const year = bars.slice(-252);
  return {
    symbol,
    regularMarketPrice: round(last.close),
    regularMarketChange: round(last.close - previous.close),
    regularMarketChangePercent: round(((last.close - previous.close) / previous.close) * 100),
    regularMarketDayLow: round(last.low),
    regularMarketDayHigh: round(last.high),
    fiftyTwoWeekLow: round(Math.min(...year.map((b) => b.low))),
    fiftyTwoWeekHigh: round(Math.max(...year.map((b) => b.high))),
    regularMarketPreviousClose: round(previous.close),
    regularMarketVolume: last.volume,
    fullExchangeName: 'XETRA',
    currency: currencyOf(symbol),
    regularMarketTime: Math.floor(Date.now() / 1000)
  };
}

function ecb(days) {
  const cubes = [];
  for (let day = new Date(), made = 0; made < days; day.setUTCDate(day.getUTCDate() - 1)) {
    if ([0, 6].includes(day.getUTCDay())) continue;
    const iso = day.toISOString().slice(0, 10);
    cubes.push(
      `<Cube time="${iso}"><Cube currency="USD" rate="${(1.05 + (made % 10) / 100).toFixed(4)}"/><Cube currency="GBP" rate="0.8500"/></Cube>`
    );
    made++;
  }
  return `<?xml version="1.0" encoding="UTF-8"?><gesmes:Envelope xmlns:gesmes="http://www.gesmes.org/xml/2002-08-01" xmlns="http://www.ecb.int/vocabulary/2002-08-01/eurofxref"><gesmes:subject>Reference rates</gesmes:subject><Cube>${cubes.join('')}</Cube></gesmes:Envelope>`;
}

const readBody = (request) =>
  new Promise((resolve) => {
    let text = '';
    request.on('data', (chunk) => (text += chunk));
    request.on('end', () => resolve(text));
  });

createServer(async (request, response) => {
  const url = new URL(request.url ?? '/', `http://127.0.0.1:${port}`);
  const path = decodeURIComponent(url.pathname);

  if (path === '/__calls') return send(response, 200, counts);

  if (path === '/sec-archives/files/company_tickers_exchange.json') {
    count('sec');
    return send(response, 200, secTickers);
  }
  if (path === `/sec-data/submissions/CIK${secCik.padStart(10, '0')}.json`) {
    count('sec');
    return send(response, 200, secSubmission);
  }
  if (path === '/sec-archives/Archives/edgar/daily-index/xbrl/companyfacts.zip') {
    count('sec');
    return sendRanged(request, response, secZip, 'application/zip');
  }
  if (path.startsWith(`/sec-archives/Archives/edgar/data/${secCik}/`) && path.endsWith('.htm')) {
    count('sec');
    return send(response, 200, secTenK, 'text/html');
  }
  if (path.startsWith('/sec-')) {
    count('sec');
    return send(response, 404, 'not found', 'text/plain');
  }

  if (path === '/xbrl/api/filings') {
    count('xbrl');
    return send(response, 200, esefIndex(url));
  }
  if (path.startsWith('/xbrl/') && path.endsWith('.json')) {
    count('xbrl');
    const report = esefReports.find((r) => path === `/xbrl${r.path}.json`);
    return report ? send(response, 200, esefReportJson(report)) : send(response, 404, 'not found', 'text/plain');
  }

  if (path === '/yahoo-cookie') {
    count('yahoo');
    response.setHeader('set-cookie', 'A3=fake-session; Path=/');
    return send(response, 404, 'no page', 'text/plain');
  }
  if (path === '/yahoo/v1/test/getcrumb') {
    count('yahoo');
    return send(response, 200, 'fake-crumb', 'text/plain');
  }
  if (path === '/yahoo/v7/finance/quote') {
    count('yahoo');
    const symbols = (url.searchParams.get('symbols') ?? '').split(',').filter(Boolean);
    return send(response, 200, { quoteResponse: { result: symbols.map(quote), error: null } });
  }
  const chartMatch = path.match(/^\/yahoo\/v8\/finance\/chart\/(.+)$/);
  if (chartMatch) {
    count('yahoo');
    return send(response, 200, chart(chartMatch[1], url));
  }
  const seriesMatch = path.match(/^\/yahoo\/ws\/fundamentals-timeseries\/v1\/finance\/timeseries\/(.+)$/);
  if (seriesMatch) {
    // INV-4: the annual accounts of a stock, invented and deterministic per symbol (no crumb, like the real endpoint). A symbol that is not a fake stock is "Not Found".
    count('yahoo-fundamentals');
    return send(response, 200, fundamentalsSeries(seriesMatch[1], (url.searchParams.get('type') ?? '').split(',').filter(Boolean)));
  }
  const summaryMatch = path.match(/^\/yahoo\/v10\/finance\/quoteSummary\/(.+)$/);
  if (summaryMatch) {
    count('yahoo');
    const symbol = summaryMatch[1];
    const price = series(symbol).at(-1).close;
    const modules = (url.searchParams.get('modules') ?? '').split(',');
    const detail = paysDividends.has(symbol)
      ? { dividendRate: { raw: round(price * 0.032) }, payoutRatio: { raw: 0.45 } }
      : { dividendRate: { raw: 0 }, payoutRatio: { raw: 0 } };
    return send(response, 200, {
      quoteSummary: {
        result: [
          {
            ...(modules.includes('assetProfile') ? { assetProfile: symbol === 'DEL.DE' ? { sector: 'Financial Services', industry: 'Banks - Regional', country: 'Spain' } : { sector: 'Industrials', industry: 'Specialty Industrial Machinery', country: 'Spain' } } : {}),
            ...(modules.includes('price')
              ? { price: { currency: currencyOf(symbol), marketCap: { raw: 2_000_000_000 }, regularMarketPrice: { raw: price }, quoteType: 'EQUITY' } }
              : {}),
            ...(modules.includes('financialData') ? { financialData: { financialCurrency: 'EUR' } } : {}),
            ...(modules.includes('defaultKeyStatistics')
              ? { defaultKeyStatistics: { enterpriseValue: { raw: 2_400_000_000 }, sharesOutstanding: { raw: 20_000_000 }, lastFiscalYearEnd: { raw: 1767139200 } } }
              : {}),
            summaryDetail: detail,
            calendarEvents: paysDividends.has(symbol)
              ? { exDividendDate: { raw: Math.floor(Date.now() / 1000) + 40 * 86400 } }
              : {}
          }
        ],
        error: null
      }
    });
  }

  if (path === '/finnhub/api/v1/stock/profile2') {
    count('finnhub');
    const known = byIsin.get(url.searchParams.get('isin') ?? '');
    return send(
      response,
      200,
      known
        ? {
            country: 'ES',
            currency: 'EUR',
            exchange: 'XETRA',
            finnhubIndustry: 'Utilities',
            name: known.name,
            ticker: known.ticker,
            weburl: 'https://empresa.example.test'
          }
        : {}
    );
  }

  if (path === '/ecb/stats/eurofxref/eurofxref-daily.xml') {
    count('ecb');
    return send(response, 200, ecb(1), 'application/xml');
  }
  if (path === '/ecb/stats/eurofxref/eurofxref-hist.xml') {
    count('ecb');
    return send(response, 200, ecb(1600), 'application/xml');
  }

  if (path === '/openfigi/v3/mapping' && request.method === 'POST') {
    count('openfigi');
    const asked = JSON.parse((await readBody(request)) || '[]');
    return send(
      response,
      200,
      asked.map((item) => {
        // INV-5: the composite US listing of the invented US company, the ticker the fake SEC knows it by.
        if (item.idValue === 'US0000000099') {
          return { data: [{ figi: 'BBGUS0000000099', name: 'ACME ROBOTICS CORP', ticker: 'ACM', exchCode: 'US', securityType: 'Common Stock', marketSector: 'Equity' }] };
        }
        const known = byIsin.get(item.idValue);
        return known
          ? {
              data: [
                {
                  figi: `BBG${item.idValue}`,
                  name: known.name,
                  ticker: known.ticker,
                  exchCode: 'GY',
                  securityType: 'Common Stock',
                  marketSector: 'Equity'
                }
              ]
            }
          : { warning: 'No identifier found.' };
      })
    );
  }

  if (path === '/frankfurt/instruments.csv') {
    count('frankfurt');
    return send(response, 200, frankfurtCsv, 'text/csv');
  }

  if (path === '/xetra/instruments.csv') {
    count('xetra');
    return send(response, 200, csv, 'text/csv');
  }

  if (path === '/wikidata/w/api.php') {
    count('wikipedia');
    if (url.searchParams.get('action') === 'query') {
      const isin = (url.searchParams.get('srsearch') ?? '').split('=').pop() ?? '';
      return send(response, 200, {
        query: { search: byIsin.has(isin) ? [{ ns: 0, title: `Q${900000 + [...byIsin.keys()].indexOf(isin)}` }] : [] }
      });
    }
    const id = url.searchParams.get('ids') ?? '';
    return send(response, 200, {
      entities: { [id]: { sitelinks: { eswiki: { site: 'eswiki', title: `Empresa ${id}` } } } }
    });
  }
  const summaryPage = path.match(/^\/wiki-(es|en)\/api\/rest_v1\/page\/summary\/(.+)$/);
  if (summaryPage) {
    count('wikipedia');
    const title = summaryPage[2].replaceAll('_', ' ');
    return send(response, 200, {
      title,
      extract: `${title} es una empresa inventada para las pruebas.`,
      content_urls: {
        desktop: { page: `https://${summaryPage[1]}.wikipedia.org/wiki/${encodeURIComponent(summaryPage[2])}` }
      }
    });
  }

  send(response, 404, { error: 'not found', path });
}).listen(port, '127.0.0.1', () => console.log(`fake market data on ${port}`));
