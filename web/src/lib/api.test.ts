import { afterEach, describe, expect, it, vi } from 'vitest';
import { apiRequest } from '@/lib/api';

afterEach(() => vi.unstubAllGlobals());

const answer = (status: number, body: string | null = null, type?: string) =>
  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: RequestInfo | URL) =>
      String(input) === '/auth/csrf'
        ? new Response(JSON.stringify({ token: 't' }), { headers: { 'content-type': 'application/json' } })
        : new Response(body, { status, headers: type ? { 'content-type': type } : {} })
    )
  );

describe('apiRequest', () => {
  it('reads a 204 and a body-less 202 (a request queued for a worker) as success with nothing to return', async () => {
    answer(204);
    expect(await apiRequest('POST', '/api/x', { body: {} })).toBeUndefined();
    answer(202);
    expect(await apiRequest('POST', '/api/x', { body: {} })).toBeUndefined();
  });

  it('still reads JSON, and refuses a success answer that is neither JSON nor accepted-without-body', async () => {
    answer(200, '{"a":1}', 'application/json');
    expect(await apiRequest('GET', '/api/x')).toEqual({ a: 1 });
    answer(200, '<html></html>', 'text/html');
    await expect(apiRequest('GET', '/api/x')).rejects.toThrow(/did not return JSON/);
  });
});
