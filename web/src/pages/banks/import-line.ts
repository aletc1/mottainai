import type { BankConnection } from '@/hooks/data/banks';
import { formatAgo } from '@/lib/format';
import type { Messages } from '@/lib/i18n/messages';

export function importLine(connection: BankConnection, t: Messages) {
  const run = connection.latestRun;
  const text = t.banks.import;
  if (run && (run.status === 'Queued' || run.status === 'Running')) return text.importing;
  if (run?.status === 'Failed') return text.failed;
  if (run?.status === 'Partial') return text.partial(formatAgo(connection.lastSyncAt));
  return connection.lastSyncAt ? text.last(formatAgo(connection.lastSyncAt)) : text.never;
}
