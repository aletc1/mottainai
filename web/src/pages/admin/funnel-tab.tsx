import { useT } from '@/lib/i18n/use-t';
import { ChecksAdmin } from '@/pages/admin/checks-admin';
import { FunnelAdmin } from '@/pages/admin/funnel-admin';
import { RunActions } from '@/pages/admin/run-actions';

/** The weekly funnel and the checks that follow it: their run buttons on top, then the run to look at. */
export function FunnelTab() {
  const t = useT().market;

  return (
    <>
      <RunActions
        actions={[
          { kind: 'Funnel', label: t.admin.refreshFunnel },
          { kind: 'Checks', label: t.checks.admin.refresh }
        ]}
      />
      <FunnelAdmin />
      <ChecksAdmin />
    </>
  );
}
