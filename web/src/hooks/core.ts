import { useMutation, useQuery, type UseMutationResult, type UseQueryResult } from '@tanstack/react-query';
import { apiRequest, type RequestOptions } from '@/lib/api';

export { ApiError } from '@/lib/api';

interface GetOptions {
  /** Non-2xx statuses whose JSON body is still a valid answer (e.g. 503 from the health endpoint). */
  acceptStatuses?: RequestOptions['acceptStatuses'];
  enabled?: boolean;
  /** Keeps what is on screen while a new key loads, when `keep(previousKey)` says the two belong together (the same page, a part of it narrowed). */
  keep?: (previousKey: readonly unknown[]) => boolean;
  /** Whether a failed request is tried once more. Left out, the client's default; an answer that is a settled "no" (a 404 with a code) is not worth the second try and its wait. */
  retry?: (failureCount: number, error: Error) => boolean;
}

/** Typed GET against the API, cached in memory by TanStack Query only (the cache is never persisted). */
export function useGet<T>(
  queryKey: readonly unknown[],
  path: string,
  options: GetOptions = {}
): UseQueryResult<T, Error> {
  return useQuery<T, Error>({
    queryKey,
    queryFn: ({ signal }) => apiRequest<T>('GET', path, { signal, acceptStatuses: options.acceptStatuses }),
    enabled: options.enabled,
    // Only when asked: an undefined `retry` would replace the client's own default.
    ...(options.retry ? { retry: options.retry } : {}),
    placeholderData: options.keep
      ? (previous, previousQuery) => (previousQuery && options.keep?.(previousQuery.queryKey) ? previous : undefined)
      : undefined
  });
}

/** A state-changing call. The API client adds the CSRF protections itself. */
export function useApiMutation<TVariables, TResult = void>(
  mutationFn: (variables: TVariables) => Promise<TResult>,
  onSuccess?: (result: TResult, variables: TVariables) => void | Promise<void>
): UseMutationResult<TResult, Error, TVariables> {
  return useMutation<TResult, Error, TVariables>({ mutationFn, onSuccess });
}
