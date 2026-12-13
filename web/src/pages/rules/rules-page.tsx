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
import { useT } from '@/lib/i18n/use-t';
import { movementTypeLabel } from '@/pages/rules/rule-model';

/** The family's rules in the order they are tried (lowest priority number first), with "run all rules" over the history. */
export function RulesPage() {
  const t = useT();
  const r = t.rules;
  const { data: rules, isPending, error } = useRules();
  const { data: categories } = useTree('categories', true);
  const { setEnabled, proposeApplyAll } = useRuleMutations();
  const [draft, setDraft] = useState<string | null>(null);

  const categoryOf = (actions: Record<string, unknown>) => {
    const id = actions.setCategory;
    return typeof id === 'string' ? (categories?.find((c) => c.id === id)?.path ?? r.removedCategory) : null;
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="space-y-1">
          <h1 className="text-2xl font-semibold tracking-tight">{r.title}</h1>
          <p className="max-w-2xl text-sm text-muted-foreground">{r.intro}</p>
        </div>
        <div className="flex gap-2">
          <Button
            variant="outline"
            disabled={proposeApplyAll.isPending}
            onClick={() => proposeApplyAll.mutate(undefined, { onSuccess: (set) => setDraft(set.id) })}
          >
            <Play /> {r.runAll}
          </Button>
          <Button asChild>
            <Link to="/rules/new">
              <Plus /> {r.newRule}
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
                <th className="py-2 pr-3 font-medium">{r.columns.order}</th>
                <th className="py-2 pr-3 font-medium">{r.columns.rule}</th>
                <th className="py-2 pr-3 font-medium">{r.columns.sets}</th>
                <th className="py-2 pr-3 font-medium">{r.columns.edited}</th>
                <th className="py-2 font-medium">{r.columns.on}</th>
              </tr>
            </thead>
            <tbody>
              {rules.map((rule) => (
                <tr key={rule.id} className={`border-b ${rule.enabled ? '' : 'text-muted-foreground'}`}>
                  <td className="py-2 pr-3 tabular-nums">{rule.priority}</td>
                  <td className="py-2 pr-3">
                    <Link to={`/rules/${rule.id}`} className="font-medium hover:underline">
                      {rule.name}
                    </Link>{' '}
                    {rule.isSystem && <Badge variant="secondary">{r.default}</Badge>}
                  </td>
                  <td className="py-2 pr-3">
                    {categoryOf(rule.actions) ??
                      (rule.actions.setMovementType
                        ? movementTypeLabel(t, String(rule.actions.setMovementType))
                        : r.tagsOnly)}
                  </td>
                  <td className="py-2 pr-3 whitespace-nowrap">
                    v{rule.version} · {formatDateTime(rule.updatedAt)}
                  </td>
                  <td className="py-2">
                    <input
                      type="checkbox"
                      aria-label={r.enabled(rule.name)}
                      checked={rule.enabled}
                      disabled={setEnabled.isPending}
                      onChange={(e) => setEnabled.mutate({ id: rule.id, enabled: e.target.checked })}
                    />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {draft && (
        <Modal title={r.runAllTitle} onClose={() => setDraft(null)}>
          <ChangeSetPanel id={draft} onChanged={() => setDraft(null)} />
        </Modal>
      )}
    </div>
  );
}
