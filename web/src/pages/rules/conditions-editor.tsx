import { Plus, Trash2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { accountLabel, useAccounts } from '@/hooks/data/accounts';
import { useMembers } from '@/hooks/data/members';
import { useT } from '@/lib/i18n/use-t';
import {
  fieldLabel,
  fields,
  movementTypeLabel,
  movementTypes,
  newRow,
  type ConditionRow,
  type ConditionsModel
} from '@/pages/rules/rule-model';

const selectClass = 'h-8 w-full rounded-lg border bg-background px-2 text-sm';

function ValueInputs({ row, onChange }: { row: ConditionRow; onChange: (patch: Partial<ConditionRow>) => void }) {
  const { data: accounts } = useAccounts();
  const { data: members } = useMembers();
  const t = useT();
  const c = t.rules.conditions;
  const kind = fields[row.field].kind;

  switch (kind) {
    case 'iban':
      if (row.op === 'isOwnAccount') return <span className="text-sm text-muted-foreground">{c.ownTransfers}</span>;
      return (
        <Input
          aria-label={c.iban}
          value={row.a}
          disabled={row.raw !== undefined}
          placeholder={c.ibanPlaceholder}
          onChange={(e) => onChange({ a: e.target.value })}
          title={row.raw !== undefined ? c.ibanSaved : undefined}
        />
      );
    case 'sign':
      return (
        <select
          aria-label={c.direction}
          className={selectClass}
          value={row.a}
          onChange={(e) => onChange({ a: e.target.value })}
        >
          <option value="">{c.choose}</option>
          <option value="debit">{c.moneyOut}</option>
          <option value="credit">{c.moneyIn}</option>
        </select>
      );
    case 'account':
      return (
        <select
          aria-label={c.account}
          className={selectClass}
          value={row.a}
          onChange={(e) => onChange({ a: e.target.value })}
        >
          <option value="">{c.choose}</option>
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
          aria-label={c.holder}
          className={selectClass}
          value={row.a}
          onChange={(e) => onChange({ a: e.target.value })}
        >
          <option value="">{c.choose}</option>
          {members?.map((m) => (
            <option key={m.userId} value={m.userId}>
              {m.displayName ?? m.email ?? c.member}
            </option>
          ))}
        </select>
      );
    case 'movementType':
      return (
        <select
          aria-label={c.movementType}
          className={selectClass}
          value={row.a}
          onChange={(e) => onChange({ a: e.target.value })}
        >
          <option value="">{c.choose}</option>
          {movementTypes.map((type) => (
            <option key={type} value={type}>
              {movementTypeLabel(t, type)}
            </option>
          ))}
        </select>
      );
    case 'number':
    case 'day':
    case 'date':
    case 'mcc': {
      const range = row.op === 'between' || kind === 'day' || kind === 'date';
      const inputType = kind === 'date' ? 'date' : kind === 'mcc' ? 'text' : 'number';
      return (
        <div className="flex items-center gap-2">
          <Input
            aria-label={range ? c.from : c.value}
            type={inputType}
            value={row.a}
            onChange={(e) => onChange({ a: e.target.value })}
          />
          {range && (
            <>
              <span className="text-sm text-muted-foreground">{c.and}</span>
              <Input
                aria-label={c.to}
                type={inputType}
                value={row.b}
                onChange={(e) => onChange({ b: e.target.value })}
              />
            </>
          )}
        </div>
      );
    }
    default:
      return (
        <Input
          aria-label={c.text}
          value={row.a}
          maxLength={200}
          placeholder={row.op === 'regex' ? c.regexPlaceholder : c.textPlaceholder}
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
  const t = useT();
  const c = t.rules.conditions;
  const update = (index: number, patch: Partial<ConditionRow>) =>
    onChange({ ...model, rows: model.rows.map((r, i) => (i === index ? { ...r, ...patch } : r)) });

  return (
    <div className="space-y-3">
      <div className="flex items-center gap-2 text-sm">
        {c.matchesWhen}
        <select
          aria-label={c.match}
          className="h-8 rounded-lg border bg-background px-2"
          value={model.mode}
          onChange={(e) => onChange({ ...model, mode: e.target.value as 'all' | 'any' })}
        >
          <option value="all">{c.all}</option>
          <option value="any">{c.any}</option>
        </select>
        {c.ofTheseIsTrue}
      </div>
      {model.rows.map((row, index) => (
        <div key={index} className="grid items-start gap-2 sm:grid-cols-[14rem_11rem_1fr_auto]">
          <select
            aria-label={c.field}
            className={selectClass}
            value={row.field}
            onChange={(e) => update(index, { ...newRow(e.target.value) })}
          >
            {Object.keys(fields).map((key) => (
              <option key={key} value={key}>
                {fieldLabel(t, key)}
              </option>
            ))}
          </select>
          <select
            aria-label={c.operator}
            className={selectClass}
            value={row.op}
            onChange={(e) => update(index, { op: e.target.value, raw: undefined })}
          >
            {fields[row.field].ops.map((op) => (
              <option key={op.value} value={op.value}>
                {t.rules.ops[op.label]}
              </option>
            ))}
          </select>
          <ValueInputs row={row} onChange={(patch) => update(index, patch)} />
          <Button
            variant="ghost"
            size="icon"
            aria-label={c.remove}
            onClick={() => onChange({ ...model, rows: model.rows.filter((_, i) => i !== index) })}
          >
            <Trash2 />
          </Button>
        </div>
      ))}
      <Button variant="outline" size="sm" onClick={() => onChange({ ...model, rows: [...model.rows, newRow()] })}>
        <Plus /> {c.add}
      </Button>
    </div>
  );
}
