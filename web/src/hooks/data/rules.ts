import { useQueryClient } from '@tanstack/react-query';
import { useApiMutation, useGet } from '@/hooks/core';
import { apiRequest } from '@/lib/api';
import type { ChangeSet, ChangeSetSummary } from '@/hooks/data/changeSets';

/** The rule language is JSON (docs/classification.md); the editor reads and writes these shapes. */
export type RuleDocument = Record<string, unknown>;

export interface Rule {
  id: string;
  name: string;
  priority: number;
  enabled: boolean;
  /** A rule installed with the family's defaults (it can be edited like any other). */
  isSystem: boolean;
  version: number;
  seedKey: string | null;
  conditions: RuleDocument;
  actions: RuleDocument;
  updatedAt: string;
}

export interface RuleVersion {
  version: number;
  name: string;
  priority: number;
  enabled: boolean;
  conditions: RuleDocument;
  actions: RuleDocument;
  createdAt: string;
}

export interface RuleDetail {
  rule: Rule;
  versions: RuleVersion[];
}

export interface RuleInput {
  name: string;
  priority: number;
  enabled: boolean;
  conditions: RuleDocument;
  actions: RuleDocument;
}

export interface RulePreview {
  errors: { location: string; code: string }[];
  scanned: number;
  matched: number;
  lockedMatched: number;
  matchedTotals: { currency: string; count: number; total: number }[];
  changed: number;
  exceedsLimit: boolean;
  diff: ChangeSetSummary | null;
  sample: {
    transactionId: string;
    bookingDate: string;
    amount: number;
    currency: string;
    description: string | null;
    counterpartyName: string | null;
    beforeCategory: string | null;
    afterCategory: string | null;
  }[];
}

export interface RuleDraft {
  name: string;
  priority: number;
  conditions: RuleDocument;
  actions: RuleDocument;
}

export const rulesKey = ['rules'] as const;

export function useRules() {
  return useGet<Rule[]>(rulesKey, '/api/rules');
}

export function useRule(id: string | null) {
  return useGet<RuleDetail>([...rulesKey, id], `/api/rules/${encodeURIComponent(id ?? '')}`, { enabled: id !== null });
}

export function useRuleMutations() {
  const queryClient = useQueryClient();
  const refresh = () => queryClient.invalidateQueries({ queryKey: rulesKey });
  return {
    save: useApiMutation(
      ({ id, rule }: { id: string | null; rule: RuleInput }) =>
        id
          ? apiRequest<Rule>('PUT', `/api/rules/${encodeURIComponent(id)}`, { body: rule })
          : apiRequest<Rule>('POST', '/api/rules', { body: rule }),
      refresh
    ),
    setEnabled: useApiMutation(
      ({ id, enabled }: { id: string; enabled: boolean }) =>
        apiRequest<Rule>('POST', `/api/rules/${encodeURIComponent(id)}/${enabled ? 'enable' : 'disable'}`),
      refresh
    ),
    /** The rule as written, without saving: what it would do to the history. Never changes anything. */
    preview: useApiMutation(({ ruleId, rule }: { ruleId: string | null; rule: RuleInput }) =>
      apiRequest<RulePreview>('POST', '/api/rules/preview', { body: { ruleId, ...rule } })
    ),
    proposeApply: useApiMutation((id: string) =>
      apiRequest<ChangeSet>('POST', `/api/rules/${encodeURIComponent(id)}/apply`)
    ),
    proposeApplyAll: useApiMutation(() => apiRequest<ChangeSet>('POST', '/api/rules/apply-all')),
    fromTransaction: useApiMutation((transactionId: string) =>
      apiRequest<RuleDraft>('POST', `/api/rules/from-transaction/${encodeURIComponent(transactionId)}`)
    )
  };
}
