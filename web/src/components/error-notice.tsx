import { AlertCircle } from 'lucide-react';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { ApiError } from '@/lib/api';
import { describeError } from '@/lib/error-messages';

/** Shows a failed request in words, from its technical code. Renders nothing when there is no error. */
export function ErrorNotice({ error, code }: { error?: Error | null; code?: string | null }) {
  const resolved = code ?? (error instanceof ApiError ? error.code : undefined);
  if (!error && !code) return null;

  return (
    <Alert variant="destructive">
      <AlertCircle />
      <AlertDescription>{describeError(resolved)}</AlertDescription>
    </Alert>
  );
}
