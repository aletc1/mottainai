import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render } from '@testing-library/react';
import type { ReactElement } from 'react';
import { MemoryRouter, Route, Routes } from 'react-router';
import { vi } from 'vitest';

/** Answers the API paths a test lists (by the start of the path), with JSON; anything else is a 404. */
export function mockApi(routes: Record<string, unknown>) {
  const calls: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: RequestInfo | URL) => {
      const path = String(input);
      calls.push(path);
      const hit = Object.keys(routes).find((prefix) => path.startsWith(prefix));
      return new Response(JSON.stringify(hit ? routes[hit] : {}), {
        status: hit ? 200 : 404,
        headers: { 'content-type': 'application/json' }
      });
    })
  );
  return calls;
}

/** A page at an address, with its own query cache (no retries, so a failure shows at once). */
export function renderAt(element: ReactElement, address: string, path = '*') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[address]}>
        <Routes>
          <Route path={path} element={element} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>
  );
}
