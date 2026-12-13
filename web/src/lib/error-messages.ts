import { currentMessages } from '@/lib/i18n/use-t';

/** What to tell the person for the technical codes of the API and of the sign-in redirect. Unknown codes get a plain failure message. */
export function describeError(code: string | undefined | null): string {
  const errors: Record<string, string> = currentMessages().errors;
  return (code && errors[code]) || errors.fallback;
}
