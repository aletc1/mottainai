import type { BankConnection } from '@/hooks/data/banks';
import { formatAgo } from '@/lib/format';

export function importLine(connection: BankConnection) {
  const run = connection.latestRun;
  if (run && (run.status === 'Queued' || run.status === 'Running')) return 'Importing…';
  if (run?.status === 'Failed') return 'Last import failed';
  if (run?.status === 'Partial') return `Last import ${formatAgo(connection.lastSyncAt)} (some accounts failed)`;
  return connection.lastSyncAt ? `Last import ${formatAgo(connection.lastSyncAt)}` : 'Not imported yet';
}
