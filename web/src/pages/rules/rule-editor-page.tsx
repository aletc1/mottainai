import { useEffect, useMemo, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router';
import { ChangeSetPanel } from '@/components/change-set-panel';
import { ErrorNotice } from '@/components/error-notice';
import { Modal } from '@/components/modal';
import { TreeSelect } from '@/components/tree-select';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Skeleton } from '@/components/ui/skeleton';
import { useRule, useRuleMutations, type RuleDocument, type RuleDraft, type RuleInput } from '@/hooks/data/rules';
import { useTree } from '@/hooks/data/trees';
import { formatDateTime } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { isGuid } from '@/lib/utils';
import { NotFoundPage } from '@/pages/not-found/not-found-page';
import { ConditionsEditor } from '@/pages/rules/conditions-editor';
import {
  actionsFromDocument,
  actionsToDocument,
  fromDocument,
  movementTypeLabel,
  movementTypes,
  newRow,
  toDocument,
  type ActionsModel,
  type ConditionsModel
} from '@/pages/rules/rule-model';
import { RulePreviewPanel } from '@/pages/rules/rule-preview';

const selectClass = 'h-8 w-full rounded-lg border bg-background px-2 text-sm';

/** Edits a rule with a live preview. Saving makes a new version; applying to the history is a separate, reviewed step. */
export function RuleEditorPage() {
  const { id } = useParams();
  if (id !== 'new' && !isGuid(id)) return <NotFoundPage />;
  return <LoadedRule ruleId={id === 'new' ? null : (id ?? null)} />;
}

function LoadedRule({ ruleId }: { ruleId: string | null }) {
  const location = useLocation();
  const draft = (location.state as { draft?: RuleDraft } | null)?.draft;
  const { data: detail, isPending, error } = useRule(ruleId);

  if (ruleId && isPending) return <Skeleton className="h-64 w-full" />;
  if (ruleId && !detail) return <ErrorNotice error={error} />;

  // The form is remounted by key when another rule or version is loaded, so it starts from the stored values.
  const source = detail?.rule;
  return (
    <RuleForm
      key={`${ruleId}-${source?.version}`}
      ruleId={ruleId}
      initial={
        source ?? {
          name: draft?.name ?? '',
          priority: draft?.priority ?? 100,
          enabled: true,
          conditions: draft?.conditions ?? {},
          actions: draft?.actions ?? {}
        }
      }
      versions={detail?.versions ?? []}
    />
  );
}

function RuleForm({
  ruleId,
  initial,
  versions
}: {
  ruleId: string | null;
  initial: RuleInput;
  versions: { version: number; name: string; createdAt: string }[];
}) {
  const t = useT();
  const ed = t.rules.editor;
  const navigate = useNavigate();
  const { data: categories } = useTree('categories');
  const { data: tags } = useTree('tags');
  const { save, preview, proposeApply } = useRuleMutations();

  const [name, setName] = useState(initial.name);
  const [priority, setPriority] = useState(String(initial.priority));
  const [enabled, setEnabled] = useState(initial.enabled);
  const parsed = useMemo(() => fromDocument(initial.conditions), [initial.conditions]);
  const [conditions, setConditions] = useState<ConditionsModel>(parsed ?? { mode: 'all', rows: [newRow()] });
  const [jsonMode, setJsonMode] = useState(parsed === null && Object.keys(initial.conditions).length > 0);
  const [json, setJson] = useState(JSON.stringify(initial.conditions, null, 2));
  const [actions, setActions] = useState<ActionsModel>(actionsFromDocument(initial.actions));
  const [tagToAdd, setTagToAdd] = useState('');
  const [applying, setApplying] = useState<string | null>(null);
  const [dirty, setDirty] = useState(ruleId === null);
  // The edit the shown preview answers: while it is not the current one, the preview is out of date.
  const [previewedKey, setPreviewedKey] = useState<string | null>(null);

  let document: RuleDocument | null = null;
  if (jsonMode) {
    try {
      document = JSON.parse(json) as RuleDocument;
    } catch {
      document = null;
    }
  } else document = toDocument(conditions);
  const actionsDocument = actionsToDocument(actions);
  const rule: RuleInput | null = document
    ? {
        name: name.trim() || ed.defaultName,
        priority: Number(priority) || 100,
        enabled,
        conditions: document,
        actions: actionsDocument
      }
    : null;

  // The preview follows the edits, a moment after the last one; a dry run never changes anything.
  const ruleKey = JSON.stringify(rule);
  const mutate = preview.mutate;
  useEffect(() => {
    if (!rule) return;
    const timer = setTimeout(
      () => mutate({ ruleId, rule: JSON.parse(ruleKey) as RuleInput }, { onSuccess: () => setPreviewedKey(ruleKey) }),
      600
    );
    return () => clearTimeout(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [ruleKey, ruleId, mutate]);

  function edit<T>(setter: (value: T) => void) {
    return (value: T) => {
      setter(value);
      setDirty(true);
    };
  }

  function toggleJson() {
    if (jsonMode) {
      const back = document ? fromDocument(document) : null;
      if (!back) return;
      setConditions(back);
    } else setJson(JSON.stringify(toDocument(conditions), null, 2));
    setJsonMode(!jsonMode);
  }

  const canSave = rule !== null && name.trim() !== '' && Object.keys(actionsDocument).length > 0;

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <p className="text-sm text-muted-foreground">
          <Link to="/rules" className="hover:underline">
            {ed.breadcrumb}
          </Link>
        </p>
        <h1 className="text-2xl font-semibold tracking-tight">{ruleId ? ed.edit : ed.new}</h1>
      </div>

      <div className="grid max-w-2xl gap-3 sm:grid-cols-[1fr_8rem]">
        <div className="space-y-1.5">
          <Label htmlFor="rule-name">{ed.name}</Label>
          <Input id="rule-name" value={name} maxLength={200} onChange={(e) => edit(setName)(e.target.value)} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="rule-priority">{ed.order}</Label>
          <Input
            id="rule-priority"
            type="number"
            min={0}
            value={priority}
            onChange={(e) => edit(setPriority)(e.target.value)}
          />
        </div>
      </div>
      <p className="text-xs text-muted-foreground">{ed.orderHint}</p>

      <section className="space-y-3">
        <div className="flex items-center justify-between gap-2">
          <h2 className="text-lg font-medium">{ed.when}</h2>
          <Button variant="ghost" size="sm" onClick={toggleJson}>
            {jsonMode ? ed.backToBuilder : ed.editAsJson}
          </Button>
        </div>
        {jsonMode ? (
          <>
            <textarea
              aria-label={ed.conditionsJson}
              className="h-56 w-full rounded-lg border bg-background p-2 font-mono text-xs"
              value={json}
              onChange={(e) => edit(setJson)(e.target.value)}
            />
            {document === null && <p className="text-sm text-destructive">{ed.invalidJson}</p>}
          </>
        ) : (
          <ConditionsEditor model={conditions} onChange={edit(setConditions)} />
        )}
      </section>

      <section className="space-y-3">
        <h2 className="text-lg font-medium">{ed.then}</h2>
        <div className="grid max-w-2xl gap-3 sm:grid-cols-2">
          <div className="space-y-1.5">
            <Label htmlFor="rule-category">{ed.setCategory}</Label>
            <TreeSelect
              id="rule-category"
              nodes={categories}
              value={actions.categoryId}
              onChange={(v) => edit(setActions)({ ...actions, categoryId: v })}
              emptyLabel={ed.leaveAsIs}
            />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="rule-type">{ed.setMovementType}</Label>
            <select
              id="rule-type"
              className={selectClass}
              value={actions.movementType}
              onChange={(e) => edit(setActions)({ ...actions, movementType: e.target.value })}
            >
              <option value="">{ed.byCategoryAndSign}</option>
              {movementTypes.map((type) => (
                <option key={type} value={type}>
                  {movementTypeLabel(t, type)}
                </option>
              ))}
            </select>
          </div>
        </div>
        <div className="max-w-2xl space-y-1.5">
          <Label htmlFor="rule-tag">{ed.addTags}</Label>
          <div className="flex flex-wrap items-center gap-2">
            {actions.tagIds.map((tagId) => (
              <Button
                key={tagId}
                variant="outline"
                size="xs"
                onClick={() => edit(setActions)({ ...actions, tagIds: actions.tagIds.filter((x) => x !== tagId) })}
              >
                {tags?.find((n) => n.id === tagId)?.path ?? ed.removedTag} ×
              </Button>
            ))}
            <div className="w-56">
              <TreeSelect
                id="rule-tag"
                nodes={tags}
                value={tagToAdd}
                emptyLabel={ed.addTag}
                exclude={new Set(actions.tagIds)}
                onChange={(v) => {
                  if (v) edit(setActions)({ ...actions, tagIds: [...actions.tagIds, v] });
                  setTagToAdd('');
                }}
              />
            </div>
          </div>
        </div>
      </section>

      <section className="space-y-3">
        <h2 className="text-lg font-medium">{ed.preview}</h2>
        <ErrorNotice error={preview.error} />
        <RulePreviewPanel
          preview={preview.data}
          pending={preview.isPending || (rule !== null && previewedKey !== ruleKey)}
        />
      </section>

      <ErrorNotice error={save.error ?? proposeApply.error} />
      <label className="flex items-center gap-2 text-sm">
        <input type="checkbox" checked={enabled} onChange={(e) => edit(setEnabled)(e.target.checked)} />
        {ed.ruleIsOn}
      </label>
      <div className="flex flex-wrap gap-2">
        <Button
          disabled={!canSave || save.isPending}
          onClick={() =>
            rule &&
            save.mutate(
              { id: ruleId, rule },
              {
                onSuccess: (saved) => {
                  setDirty(false);
                  navigate(`/rules/${saved.id}`, { replace: true });
                }
              }
            )
          }
        >
          {ed.save}
        </Button>
        {ruleId && (
          <Button
            variant="outline"
            disabled={dirty || proposeApply.isPending}
            title={dirty ? ed.saveFirst : undefined}
            onClick={() => proposeApply.mutate(ruleId, { onSuccess: (set) => setApplying(set.id) })}
          >
            {ed.applyToHistory}
          </Button>
        )}
      </div>

      {versions.length > 0 && (
        <section className="space-y-2">
          <h2 className="text-lg font-medium">{ed.versions}</h2>
          <ul className="text-sm text-muted-foreground">
            {versions.map((v) => (
              <li key={v.version}>
                v{v.version} · {v.name} · {formatDateTime(v.createdAt)}
              </li>
            ))}
          </ul>
        </section>
      )}

      {applying && (
        <Modal title={ed.applyTitle} onClose={() => setApplying(null)}>
          <ChangeSetPanel id={applying} onChanged={() => setApplying(null)} />
        </Modal>
      )}
    </div>
  );
}
