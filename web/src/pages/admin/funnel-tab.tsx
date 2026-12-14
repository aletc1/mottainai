import { useT } from '@/lib/i18n/use-t';
import { FunnelAdmin } from '@/pages/admin/funnel-admin';
import { RunActions } from '@/pages/admin/run-actions';

/** The weekly funnel: its run button on top, then the run to look at. */
export function FunnelTab() {
  const a = useT().market.admin;

  return (
    <>
      <RunActions actions={[{ kind: 'Funnel', label: a.refreshFunnel }]} />
      <FunnelAdmin />
    </>
  );
}
