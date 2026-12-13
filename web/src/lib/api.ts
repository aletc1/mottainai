/** Thrown when the API answers with an error. `code` is the stable technical code of the problem+json body (its `title`), never free text. */
export class ApiError extends Error {
  readonly status: number;
  readonly code?: string;

  constructor(status: number, message: string, code?: string) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
  }
}

/** Sent on every request: a custom header cannot be added by a page of another site without a CORS preflight, which the API never approves. */
const REQUEST_HEADER = 'X-Mottainai-Request';
const XSRF_HEADER = 'X-XSRF-TOKEN';

let csrfToken: string | null = null;
let csrfInFlight: Promise<string> | null = null;

/** The antiforgery token is bound to the signed-in person, so it is forgotten whenever the session changes. */
export function resetCsrfToken() {
  csrfToken = null;
  csrfInFlight = null;
}

async function getCsrfToken(): Promise<string> {
  if (csrfToken) return csrfToken;
  csrfInFlight ??= fetch('/auth/csrf', {
    headers: { Accept: 'application/json', [REQUEST_HEADER]: '1' },
    cache: 'no-store'
  })
    .then(async (response) => {
      if (!response.ok) throw new ApiError(response.status, 'Could not get the security token');
      csrfToken = ((await response.json()) as { token: string }).token;
      return csrfToken;
    })
    .finally(() => {
      csrfInFlight = null;
    });
  return csrfInFlight;
}

export interface RequestOptions {
  body?: unknown;
  signal?: AbortSignal;
  /** Non-2xx statuses whose JSON body is still a valid answer (e.g. 503 from the health endpoint). */
  acceptStatuses?: readonly number[];
}

async function problemCode(response: Response): Promise<string | undefined> {
  if (!response.headers.get('content-type')?.includes('json')) return undefined;
  try {
    return ((await response.json()) as { title?: string }).title;
  } catch {
    return undefined;
  }
}

/**
 * The only way the SPA talks to the API. Same origin (the session cookie travels by itself, never a token in a header), JSON, and for every
 * state-changing request the custom header and the antiforgery token, added here so no page can forget them.
 */
export async function apiRequest<T>(
  method: string,
  path: string,
  options: RequestOptions = {},
  retried = false
): Promise<T> {
  const unsafe = method !== 'GET' && method !== 'HEAD';
  const headers: Record<string, string> = { Accept: 'application/json', [REQUEST_HEADER]: '1' };
  if (unsafe) headers[XSRF_HEADER] = await getCsrfToken();
  // A file is sent as multipart (the browser sets the boundary); everything else is JSON.
  const isForm = options.body instanceof FormData;
  if (options.body !== undefined && !isForm) headers['Content-Type'] = 'application/json';

  const response = await fetch(path, {
    method,
    headers,
    body: options.body === undefined ? undefined : isForm ? (options.body as FormData) : JSON.stringify(options.body),
    signal: options.signal,
    credentials: 'same-origin'
  });

  if (!response.ok && !options.acceptStatuses?.includes(response.status)) {
    const code = await problemCode(response);
    if (response.status === 400 && code === 'antiforgery' && !retried) {
      resetCsrfToken();
      return apiRequest<T>(method, path, options, true);
    }
    throw new ApiError(response.status, `${method} ${path} failed with status ${response.status}`, code);
  }

  // 204, and 202 Accepted with no body (a request queued for a worker): nothing to read.
  if (response.status === 204 || (response.status === 202 && !response.headers.get('content-type')?.includes('json'))) {
    return undefined as T;
  }

  // A proxy or ingress error page (HTML) can carry an accepted status such as 503. Anything that is not JSON is reported with its status.
  if (!response.headers.get('content-type')?.includes('json')) {
    throw new ApiError(response.status, `${method} ${path} did not return JSON (status ${response.status})`);
  }

  return (await response.json()) as T;
}
