import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Button } from '@/components/ui/button';
import {
  isRunning,
  useReconnectBankConnection,
  useRevokeBankConnection,
  useSyncBankConnection,
  type BankConnection
} from '@/hooks/data/banks';
import { useT } from '@/lib/i18n/use-t';

/** Sync now, Reconnect and Revoke. Reconnect and Revoke are for the person who connected the bank (Revoke also for a family Owner), as the server decides. */
export function ConnectionActions({ connection, onRevoked }: { connection: BankConnection; onRevoked?: () => void }) {
  const t = useT().banks.actions;
  const sync = useSyncBankConnection();
  const reconnect = useReconnectBankConnection();
  const revoke = useRevokeBankConnection();
  const [confirming, setConfirming] = useState(false);

  // The statuses a person can still sync: the access works, even when it expires soon or the bank asked us to wait (a manual sync is the person's own call).
  const usable = ['Active', 'Expiring', 'ExpiringSoon', 'RateLimited'].includes(connection.status);
  const running = isRunning(connection.latestRun?.status);

  return (
    <div className="space-y-2">
      <div className="flex flex-wrap gap-2">
        {usable && (connection.isMine || connection.canRevoke) && (
          <Button size="sm" onClick={() => sync.mutate(connection.id)} disabled={sync.isPending || running}>
            {running ? t.importing : t.syncNow}
          </Button>
        )}
        {connection.isMine && connection.status !== 'Revoked' && (
          <Button
            size="sm"
            variant={usable ? 'outline' : 'default'}
            disabled={reconnect.isPending}
            onClick={() =>
              reconnect.mutate(connection.id, {
                // The bank's own page: a full navigation, the address is one-time and is not kept anywhere.
                onSuccess: ({ redirectUrl }) => window.location.assign(redirectUrl)
              })
            }
          >
            {t.reconnect}
          </Button>
        )}
        {connection.canRevoke && connection.status !== 'Revoked' && !confirming && (
          <Button size="sm" variant="outline" onClick={() => setConfirming(true)}>
            {t.revoke}
          </Button>
        )}
      </div>
      {confirming && (
        <div className="space-y-2 rounded-lg border bg-muted/40 p-3 text-sm">
          <p>{t.revokeNotice}</p>
          <div className="flex gap-2">
            <Button
              size="sm"
              variant="destructive"
              disabled={revoke.isPending}
              onClick={() =>
                revoke.mutate(connection.id, {
                  onSuccess: () => {
                    setConfirming(false);
                    onRevoked?.();
                  }
                })
              }
            >
              {t.revokeConnection}
            </Button>
            <Button size="sm" variant="outline" onClick={() => setConfirming(false)}>
              {t.cancel}
            </Button>
          </div>
        </div>
      )}
      <ErrorNotice error={sync.error ?? reconnect.error ?? revoke.error} />
    </div>
  );
}
