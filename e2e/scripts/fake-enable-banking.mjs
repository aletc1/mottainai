// A fake Enable Banking for the end-to-end tests: the endpoints the application calls, answered from the captured sandbox fixtures under tests/fixtures/enablebanking
// (synthetic data, committed), plus a "bank" page where the person authorises. Nothing here is real and no request is verified (the connector's signature is not checked).
//
// The bank page is served from 127.0.0.1 while the application is on localhost: browsers treat those as different SITES, so the bank's link back to the
// application is a genuine cross-site top-level navigation. That is the case the SameSite=Lax session cookie has to survive (docs/enable-banking-client.md).
import { createServer } from 'node:http';
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..', 'tests', 'fixtures', 'enablebanking');
const read = (...parts) => readFileSync(join(root, ...parts), 'utf8');
const port = Number(process.env.FAKE_EB_PORT ?? 5382);
const appOrigin = process.env.FAKE_EB_APP_ORIGIN ?? 'http://localhost:5381';

const pages = Array.from({ length: 6 }, (_, i) =>
  JSON.parse(read('mock-aspsp', 'acc01', `transactions-page-${String(i + 1).padStart(3, '0')}.json`))
);
const nextPage = new Map(pages.slice(0, -1).map((page, i) => [page.continuation_key, pages[i + 1]]));
let sessions = 0;
// A switch the specs flip over HTTP (POST /__mode?m=ok|rate-limit|expired) to make the "bank" refuse data calls, like a real one does.
const state = { authorisations: [], mode: 'ok' };

function send(response, status, body, type = 'application/json') {
  response.writeHead(status, { 'content-type': type, 'cache-control': 'no-store' });
  response.end(typeof body === 'string' ? body : JSON.stringify(body));
}

function kidOf(authorization) {
  try {
    const header = authorization?.split(' ').pop()?.split('.')[0] ?? '';
    return JSON.parse(Buffer.from(header, 'base64url').toString('utf8')).kid;
  } catch {
    return undefined;
  }
}

const body = (request) =>
  new Promise((resolve) => {
    let text = '';
    request.on('data', (chunk) => (text += chunk));
    request.on('end', () => resolve(text ? JSON.parse(text) : {}));
  });

createServer(async (request, response) => {
  const url = new URL(request.url ?? '/', `http://127.0.0.1:${port}`);
  const path = url.pathname;

  if (request.method === 'GET' && path === '/application') {
    return send(response, 200, {
      name: 'E2E connector',
      description: 'end-to-end test',
      kid: kidOf(request.headers.authorization),
      environment: 'SANDBOX',
      redirect_urls: [`${appOrigin}/banking/callback`],
      active: true,
      countries: ['ES'],
      services: ['AIS']
    });
  }
  if (request.method === 'GET' && path === '/aspsps') return send(response, 200, read('synthetic', 'aspsps.json'));
  if (request.method === 'POST' && path === '/auth') {
    const auth = await body(request);
    state.authorisations.push(auth);
    const link = new URL(`http://127.0.0.1:${port}/bank`);
    link.searchParams.set('state', auth.state);
    link.searchParams.set('redirect', auth.redirect_url);
    return send(response, 200, {
      url: link.toString(),
      authorization_id: `auth-${state.authorisations.length}`,
      psu_id_hash: 'h'
    });
  }
  if (request.method === 'POST' && path === '/sessions') {
    const session = JSON.parse(read('mock-aspsp', 'session.json'));
    sessions += 1;
    session.session_id = `e2e-session-${sessions}`;
    session.accounts = [
      {
        uid: `e2e-uid-${sessions}`,
        identification_hash: `E2E-HASH-${sessions}`,
        cash_account_type: 'CACC',
        currency: 'DKK',
        product: null
      }
    ];
    return send(response, 200, session);
  }
  if (request.method === 'DELETE' && path.startsWith('/sessions/')) return send(response, 200, {});
  if (request.method === 'POST' && path === '/__mode') {
    state.mode = url.searchParams.get('m') ?? 'ok';
    return send(response, 200, { mode: state.mode });
  }
  if (request.method === 'GET' && /\/accounts\//.test(path) && state.mode === 'rate-limit') {
    response.setHeader('retry-after', '7200');
    return send(response, 429, { code: 429, message: 'rate limit', error: 'ASPSP_RATE_LIMIT_EXCEEDED' });
  }
  if (request.method === 'GET' && /\/accounts\//.test(path) && state.mode === 'expired')
    return send(response, 401, { code: 401, message: 'expired', error: 'EXPIRED_SESSION' });
  if (request.method === 'GET' && path.endsWith('/details'))
    return send(response, 200, read('mock-aspsp', 'acc01', 'details.json'));
  if (request.method === 'GET' && path.endsWith('/balances'))
    return send(response, 200, read('mock-aspsp', 'acc01', 'balances.json'));
  if (request.method === 'GET' && path.endsWith('/transactions')) {
    if (url.searchParams.get('transaction_status') === 'PDNG') return send(response, 200, { transactions: [] });
    const key = url.searchParams.get('continuation_key');
    return send(response, 200, key ? (nextPage.get(key) ?? { transactions: [] }) : pages[0]);
  }

  // The bank's own page: one link, followed by the person. The test clicks it.
  if (request.method === 'GET' && path === '/bank') {
    const target = new URL(url.searchParams.get('redirect') ?? `${appOrigin}/banking/callback`);
    target.searchParams.set('code', `e2e-code-${Date.now()}`);
    target.searchParams.set('state', url.searchParams.get('state') ?? '');
    return send(
      response,
      200,
      `<!doctype html><title>Fake bank</title><h1>Fake bank</h1><p>Authorise sharing your accounts.</p><a href="${target.toString().replaceAll('&', '&amp;')}">Authorise</a>`,
      'text/html'
    );
  }

  return send(response, 404, { code: 404, message: 'NOT_FOUND', error: 'NOT_FOUND' });
}).listen(port, '127.0.0.1');
