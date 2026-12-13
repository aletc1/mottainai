import type { BankAccount } from '@/hooks/data/accounts';
import type { Messages } from '@/lib/i18n/messages';

export interface AccountGroup {
  /** `joint`, `none` or the holder's user id. */
  key: string;
  label: string;
  accounts: BankAccount[];
}

export interface CurrencyTotal {
  currency: string;
  total: number;
  accounts: number;
}

/** The accounts of a person, then the joint ones, then those nobody holds yet. A person's name comes from the account itself. */
export function groupByHolder(accounts: BankAccount[], t: Messages): AccountGroup[] {
  const groups = new Map<string, AccountGroup>();
  const add = (key: string, label: string, account: BankAccount) => {
    const group = groups.get(key) ?? { key, label, accounts: [] };
    group.accounts.push(account);
    groups.set(key, group);
  };
  for (const account of accounts) {
    if (account.holders.length === 0) add('none', t.accounts.noHolderYet, account);
    else if (account.holders.length > 1) add('joint', t.accounts.jointAccounts, account);
    else add(account.holders[0].userId, account.holders[0].name ?? t.accounts.member, account);
  }
  const rank = (g: AccountGroup) => (g.key === 'none' ? 2 : g.key === 'joint' ? 1 : 0);
  return [...groups.values()].sort((a, b) => rank(a) - rank(b) || a.label.localeCompare(b.label, 'es'));
}

/** The balances of the active accounts that have one, added per currency, never across currencies. A card with a negative balance is a debt and lowers the total. */
export function totalsByCurrency(accounts: BankAccount[]): CurrencyTotal[] {
  const totals = new Map<string, CurrencyTotal>();
  for (const account of accounts) {
    if (!account.isActive || !account.balance) continue;
    const entry = totals.get(account.balance.currency) ?? { currency: account.balance.currency, total: 0, accounts: 0 };
    entry.total += account.balance.amount;
    entry.accounts += 1;
    totals.set(account.balance.currency, entry);
  }
  return [...totals.values()].sort((a, b) => a.currency.localeCompare(b.currency));
}

export const connectionStatusText = (status: string, t: Messages) => t.accounts.connectionStatus[status] ?? status;
