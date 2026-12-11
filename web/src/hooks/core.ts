import { useQuery, type UseQueryResult } from '@tanstack/react-query';

/** Thrown when the API answers with a status the caller did not declare as acceptable. */
export class ApiError extends Error {
  readonly status: number;

  constructor(status: number, message: string) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
  }
}

interface GetOptions {
  /** Non-2xx statuses whose JSON body is still a valid answer (e.g. 503 from the health endpoint). */
  acceptStatuses?: readonly number[];
}

async function getJson<T>(path: string, signal: AbortSignal, options: GetOptions): Promise<T> {
  // The API is on the same origin: no base URL, no CORS, and the session cookie travels by itself.
  const response = await fetch(path, { headers: { Accept: 'application/json' }, signal });

  if (!response.ok && !options.acceptStatuses?.includes(response.status)) {
    throw new ApiError(response.status, `GET ${path} failed with status ${response.status}`);
  }

  return (await response.json()) as T;
}

/** Typed GET against the API, cached in memory by TanStack Query only (never persisted). */
export function useGet<T>(
  queryKey: readonly unknown[],
  path: string,
  options: GetOptions = {}
): UseQueryResult<T, Error> {
  return useQuery<T, Error>({
    queryKey,
    queryFn: ({ signal }) => getJson<T>(path, signal, options)
  });
}
