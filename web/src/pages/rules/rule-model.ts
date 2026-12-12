import type { RuleDocument } from '@/hooks/data/rules';

/** One condition row as the editor holds it: text fields, turned into the rule language's JSON on save. */
export interface ConditionRow {
  field: string;
  op: string;
  a: string;
  b: string;
  /** The stored value of an IBAN condition (hash and masked form): kept as it is, never shown in clear because it never was. */
  raw?: unknown;
}

export interface ConditionsModel {
  mode: 'all' | 'any';
  rows: ConditionRow[];
}

export type FieldKind =
  'text' | 'iban' | 'number' | 'sign' | 'account' | 'holder' | 'mcc' | 'movementType' | 'day' | 'date';

interface FieldDef {
  label: string;
  kind: FieldKind;
  ops: { value: string; label: string }[];
}

const textOps = [
  { value: 'contains', label: 'contains' },
  { value: 'notContains', label: 'does not contain' },
  { value: 'equals', label: 'is exactly' },
  { value: 'startsWith', label: 'starts with' },
  { value: 'regex', label: 'matches the pattern' }
];
const numberOps = [
  { value: 'eq', label: 'is' },
  { value: 'gt', label: 'is more than' },
  { value: 'gte', label: 'is at least' },
  { value: 'lt', label: 'is less than' },
  { value: 'lte', label: 'is at most' },
  { value: 'between', label: 'is between' }
];

export const fields: Record<string, FieldDef> = {
  text: { label: 'Description or counterparty', kind: 'text', ops: textOps },
  description: { label: 'Description', kind: 'text', ops: textOps },
  counterpartyName: { label: 'Counterparty name', kind: 'text', ops: textOps },
  counterpartyIban: {
    label: 'Counterparty IBAN',
    kind: 'iban',
    ops: [
      { value: 'equals', label: 'is' },
      { value: 'isOwnAccount', label: 'is one of the family’s own accounts' }
    ]
  },
  amount: { label: 'Amount (credits positive)', kind: 'number', ops: numberOps },
  absAmount: { label: 'Amount, ignoring the sign', kind: 'number', ops: numberOps },
  sign: { label: 'Direction', kind: 'sign', ops: [{ value: 'is', label: 'is' }] },
  account: { label: 'Account', kind: 'account', ops: [{ value: 'in', label: 'is' }] },
  holder: { label: 'Holder', kind: 'holder', ops: [{ value: 'in', label: 'is' }] },
  mcc: {
    label: 'Merchant category (MCC)',
    kind: 'mcc',
    ops: [
      { value: 'in', label: 'is one of' },
      { value: 'between', label: 'is between' }
    ]
  },
  bankTxCode: {
    label: 'Bank transaction code',
    kind: 'text',
    ops: [
      { value: 'equals', label: 'is' },
      { value: 'contains', label: 'contains' }
    ]
  },
  movementType: { label: 'Movement type', kind: 'movementType', ops: [{ value: 'in', label: 'is' }] },
  dayOfMonth: { label: 'Day of the month', kind: 'day', ops: [{ value: 'between', label: 'is between' }] },
  date: { label: 'Booking date', kind: 'date', ops: [{ value: 'between', label: 'is between' }] }
};

export const movementTypes = ['Income', 'Expense', 'InternalTransfer', 'Refund', 'Saving', 'DebtPayment'];

export function newRow(field = 'text'): ConditionRow {
  return { field, op: fields[field].ops[0].value, a: '', b: '' };
}

function asString(value: unknown): string {
  return typeof value === 'string' || typeof value === 'number' ? String(value) : '';
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

/** The rows of a flat rule, or null when the rule uses something the builder cannot show (nested groups, unknown fields): the editor then offers the JSON. */
export function fromDocument(doc: RuleDocument): ConditionsModel | null {
  const mode = Array.isArray(doc.all) ? 'all' : Array.isArray(doc.any) ? 'any' : null;
  if (!mode) return null;
  const rows: ConditionRow[] = [];
  for (const item of doc[mode] as unknown[]) {
    if (!isObject(item) || typeof item.field !== 'string' || typeof item.op !== 'string' || !(item.field in fields))
      return null;
    const def = fields[item.field];
    const row: ConditionRow = { field: item.field, op: item.op, a: '', b: '' };
    const v = item.value;
    switch (def.kind) {
      case 'iban':
        if (item.op === 'equals') {
          if (!isObject(v) || typeof v.masked !== 'string') return null;
          row.raw = v;
          row.a = v.masked;
        }
        break;
      case 'number':
        if (isObject(v)) {
          row.a = asString(v.min);
          row.b = asString(v.max);
        } else row.a = asString(v);
        break;
      case 'account':
      case 'holder':
      case 'movementType':
        if (!Array.isArray(v) || v.length !== 1) return null;
        row.a = asString(v[0]);
        break;
      case 'mcc':
        if (Array.isArray(v)) row.a = v.map(asString).join(', ');
        else if (isObject(v)) {
          row.a = asString(v.from);
          row.b = asString(v.to);
        } else return null;
        break;
      case 'day':
      case 'date':
        if (!isObject(v)) return null;
        row.a = asString(v.from);
        row.b = asString(v.to);
        break;
      default:
        row.a = asString(v);
    }
    rows.push(row);
  }
  return { mode, rows };
}

export function toDocument(model: ConditionsModel): RuleDocument {
  return {
    [model.mode]: model.rows.map((row) => {
      const kind = fields[row.field].kind;
      let value: unknown;
      switch (kind) {
        case 'iban':
          value = row.op === 'isOwnAccount' ? true : (row.raw ?? { iban: row.a });
          break;
        case 'number':
          value =
            row.op === 'between'
              ? { min: row.a === '' ? undefined : Number(row.a), max: row.b === '' ? undefined : Number(row.b) }
              : Number(row.a);
          break;
        case 'account':
        case 'holder':
        case 'movementType':
          value = [row.a];
          break;
        case 'mcc':
          value =
            row.op === 'between'
              ? { from: row.a, to: row.b }
              : row.a
                  .split(',')
                  .map((s) => s.trim())
                  .filter(Boolean);
          break;
        case 'day':
          value = { from: Number(row.a), to: Number(row.b) };
          break;
        case 'date':
          value = { from: row.a || null, to: row.b || null };
          break;
        default:
          value = row.a;
      }
      return { field: row.field, op: row.op, value };
    })
  };
}

export interface ActionsModel {
  categoryId: string;
  tagIds: string[];
  movementType: string;
}

export function actionsFromDocument(doc: RuleDocument): ActionsModel {
  return {
    categoryId: typeof doc.setCategory === 'string' ? doc.setCategory : '',
    tagIds: Array.isArray(doc.addTags) ? (doc.addTags as string[]) : [],
    movementType: typeof doc.setMovementType === 'string' ? doc.setMovementType : ''
  };
}

export function actionsToDocument(model: ActionsModel): RuleDocument {
  const doc: RuleDocument = {};
  if (model.categoryId) doc.setCategory = model.categoryId;
  if (model.tagIds.length > 0) doc.addTags = model.tagIds;
  if (model.movementType) doc.setMovementType = model.movementType;
  return doc;
}
