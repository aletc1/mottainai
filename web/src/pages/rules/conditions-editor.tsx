import { Plus, Trash2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { accountLabel, useAccounts } from '@/hooks/data/accounts';
import { useMembers } from '@/hooks/data/members';
import { fields, movementTypes, newRow, type ConditionRow, type ConditionsModel } from '@/pages/rules/rule-model';

const selectClass = 'h-8 w-full rounded-lg border bg-background px-2 text-sm';

function ValueInputs({ row, onChange }: { row: ConditionRow; onChange: (patch: Partial<ConditionRow>) => void }) {
  const { data: accounts } = useAccounts();
  const { data: members } = useMembers();
  const kind = fields[row.field].kind;

  switch (kind) {
    case 'iban':
      if (row.op === 'isOwnAccount')
        return <span className="text-sm text-muted-foreground">Transfers between your own accounts</span>;
      return (
        <Input
          aria-label="IBAN"
          value={row.a}
          disabled={row.raw !== undefined}
          placeholder="ES91 …"
          onChange={(e) => onChange({ a: e.target.value })}
          title={row.raw !== undefined ? 'Saved as a hash: delete the condition to enter another IBAN' : undefined}
        />
      );
    case 'sign':
      return (
        <select
          aria-label="Direction"
          className={selectClass}
          value={row.a}
          onChange={(e) => onChange({ a: e.target.value })}
        >
          <option value="">Choose…</option>
          <option value="debit">Money out</option>
          <option value="credit">Money in</option>
        </select>
      );
    case 'account':
      return (
        <select
          aria-label="Account"
          className={selectClass}
          value={row.a}
          onChange={(e) => onChange({ a: e.target.value })}
        >
          <option value="">Choose…</option>
          {accounts?.map((a) => (
            <option key={a.id} value={a.id}>
              {accountLabel(a)}
            </option>
          ))}
        </select>
      );
    case 'holder':
      return (
        <select
          aria-label="Holder"
          className={selectClass}
          value={row.a}
          onChange={(e) => onChange({ a: e.target.value })}
        >
          <option value="">Choose…</option>
          {members?.map((m) => (
            <option key={m.userId} value={m.userId}>
              {m.displayName ?? m.email ?? 'Member'}
            </option>
          ))}
        </select>
      );
    case 'movementType':
      return (
        <select
          aria-label="Movement type"
          className={selectClass}
          value={row.a}
          onChange={(e) => onChange({ a: e.target.value })}
        >
          <option value="">Choose…</option>
          {movementTypes.map((t) => (
            <option key={t} value={t}>
              {t}
            </option>
          ))}
        </select>
      );
    case 'number':
    case 'day':
    case 'date':
    case 'mcc': {
      const range = row.op === 'between' || kind === 'day' || kind === 'date';
      const type = kind === 'date' ? 'date' : kind === 'mcc' ? 'text' : 'number';
      return (
        <div className="flex items-center gap-2">
          <Input
            aria-label={range ? 'From' : 'Value'}
            type={type}
            value={row.a}
            onChange={(e) => onChange({ a: e.target.value })}
          />
          {range && (
            <>
              <span className="text-sm text-muted-foreground">and</span>
              <Input aria-label="To" type={type} value={row.b} onChange={(e) => onChange({ b: e.target.value })} />
            </>
          )}
        </div>
      );
    }
    default:
      return (
        <Input
          aria-label="Text"
          value={row.a}
          maxLength={200}
          placeholder={row.op === 'regex' ? 'Pattern, e.g. \\b(TGSS|SEGURIDAD SOCIAL)\\b' : 'Text'}
          onChange={(e) => onChange({ a: e.target.value })}
        />
      );
  }
}

/** The conditions of a rule as rows. Case and accents never matter for text. */
export function ConditionsEditor({
  model,
  onChange
}: {
  model: ConditionsModel;
  onChange: (model: ConditionsModel) => void;
}) {
  const update = (index: number, patch: Partial<ConditionRow>) =>
    onChange({ ...model, rows: model.rows.map((r, i) => (i === index ? { ...r, ...patch } : r)) });

  return (
    <div className="space-y-3">
      <div className="flex items-center gap-2 text-sm">
        A movement matches when
        <select
          aria-label="Match"
          className="h-8 rounded-lg border bg-background px-2"
          value={model.mode}
          onChange={(e) => onChange({ ...model, mode: e.target.value as 'all' | 'any' })}
        >
          <option value="all">all</option>
          <option value="any">any</option>
        </select>
        of these is true:
      </div>
      {model.rows.map((row, index) => (
        <div key={index} className="grid items-start gap-2 sm:grid-cols-[14rem_11rem_1fr_auto]">
          <select
            aria-label="Field"
            className={selectClass}
            value={row.field}
            onChange={(e) => update(index, { ...newRow(e.target.value) })}
          >
            {Object.entries(fields).map(([key, def]) => (
              <option key={key} value={key}>
                {def.label}
              </option>
            ))}
          </select>
          <select
            aria-label="Operator"
            className={selectClass}
            value={row.op}
            onChange={(e) => update(index, { op: e.target.value, raw: undefined })}
          >
            {fields[row.field].ops.map((op) => (
              <option key={op.value} value={op.value}>
                {op.label}
              </option>
            ))}
          </select>
          <ValueInputs row={row} onChange={(patch) => update(index, patch)} />
          <Button
            variant="ghost"
            size="icon"
            aria-label="Remove condition"
            onClick={() => onChange({ ...model, rows: model.rows.filter((_, i) => i !== index) })}
          >
            <Trash2 />
          </Button>
        </div>
      ))}
      <Button variant="outline" size="sm" onClick={() => onChange({ ...model, rows: [...model.rows, newRow()] })}>
        <Plus /> Add a condition
      </Button>
    </div>
  );
}
