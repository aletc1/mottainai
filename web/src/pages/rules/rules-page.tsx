import { Play, Plus } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router';
import { ChangeSetPanel } from '@/components/change-set-panel';
import { ErrorNotice } from '@/components/error-notice';
import { Modal } from '@/components/modal';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { useRuleMutations, useRules } from '@/hooks/data/rules';
import { useTree } from '@/hooks/data/trees';
import { formatDateTime } from '@/lib/format';

/** The family's rules in the order they are tried (lowest priority number first), with "run all rules" over the history. */
export function RulesPage() {
  const { data: rules, isPending, error } = useRules();
  const { data: categories } = useTree('categories', true);
  const { setEnabled, proposeApplyAll } = useRuleMutations();
  const [draft, setDraft] = useState<string | null>(null);

  const categoryOf = (actions: Record<string, unknown>) => {
    const id = actions.setCategory;
    return typeof id === 'string' ? (categories?.find((c) => c.id === id)?.path ?? 'Removed category') : null;
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="space-y-1">
          <h1 className="text-2xl font-semibold tracking-tight">Rules</h1>
          <p className="max-w-2xl text-sm text-muted-foreground">
            Rules classify movements by what they say. The first rule that matches (lowest number) sets the category; a
            category you set by hand is never changed by a rule. New movements are classified when they arrive; to
            change the history, use "Run all rules" or apply one rule.
          </p>
        </div>
        <div className="flex gap-2">
          <Button
            variant="outline"
            disabled={proposeApplyAll.isPending}
            onClick={() => proposeApplyAll.mutate(undefined, { onSuccess: (set) => setDraft(set.id) })}
          >
            <Play /> Run all rules
          </Button>
          <Button asChild>
            <Link to="/rules/new">
              <Plus /> New rule
            </Link>
          </Button>
        </div>
      </div>

      <ErrorNotice error={error ?? setEnabled.error ?? proposeApplyAll.error} />
      {isPending && <Skeleton className="h-48 w-full" />}
      {rules && (
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="border-b text-left text-muted-foreground">
                <th className="py-2 pr-3 font-medium">Order</th>
                <th className="py-2 pr-3 font-medium">Rule</th>
                <th className="py-2 pr-3 font-medium">Sets</th>
                <th className="py-2 pr-3 font-medium">Edited</th>
                <th className="py-2 font-medium">On</th>
              </tr>
            </thead>
            <tbody>
              {rules.map((r) => (
                <tr key={r.id} className={`border-b ${r.enabled ? '' : 'text-muted-foreground'}`}>
                  <td className="py-2 pr-3 tabular-nums">{r.priority}</td>
                  <td className="py-2 pr-3">
                    <Link to={`/rules/${r.id}`} className="font-medium hover:underline">
                      {r.name}
                    </Link>{' '}
                    {r.isSystem && <Badge variant="secondary">Default</Badge>}
                  </td>
                  <td className="py-2 pr-3">
                    {categoryOf(r.actions) ??
                      (r.actions.setMovementType ? String(r.actions.setMovementType) : 'Tags only')}
                  </td>
                  <td className="py-2 pr-3 whitespace-nowrap">
                    v{r.version} · {formatDateTime(r.updatedAt)}
                  </td>
                  <td className="py-2">
                    <input
                      type="checkbox"
                      aria-label={`${r.name} enabled`}
                      checked={r.enabled}
                      disabled={setEnabled.isPending}
                      onChange={(e) => setEnabled.mutate({ id: r.id, enabled: e.target.checked })}
                    />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {draft && (
        <Modal title="Run all rules over the history" onClose={() => setDraft(null)}>
          <ChangeSetPanel id={draft} onChanged={() => setDraft(null)} />
        </Modal>
      )}
    </div>
  );
}
