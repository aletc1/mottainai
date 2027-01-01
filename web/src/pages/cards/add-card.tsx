import { useState } from 'react';
import { useNavigate } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { accountLabel, type BankAccount } from '@/hooks/data/accounts';
import { useCreateCard } from '@/hooks/data/cards';
import { useT } from '@/lib/i18n/use-t';

/** A card fed by files: which account pays its bill and the text that tells the bill apart. */
export function AddCard({ accounts }: { accounts: BankAccount[] }) {
  const t = useT();
  const c = t.cards.add;
  const navigate = useNavigate();
  const create = useCreateCard();
  const [open, setOpen] = useState(false);
  const [accountId, setAccountId] = useState('');
  const [name, setName] = useState('');
  const [text, setText] = useState('');
  const payers = accounts.filter((a) => a.connectionId !== null && a.currency === 'EUR' && a.kind !== 'Card');
  if (payers.length === 0) return null;

  if (!open) {
    return (
      <Button variant="outline" onClick={() => setOpen(true)}>
        {c.button}
      </Button>
    );
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>{c.title}</CardTitle>
        <CardDescription>{c.description}</CardDescription>
      </CardHeader>
      <CardContent>
        <form
          className="grid gap-3 sm:grid-cols-2"
          onSubmit={(event) => {
            event.preventDefault();
            create.mutate(
              { settlementAccountId: accountId, name, settlementText: text },
              { onSuccess: ({ id }) => navigate(`/cards/${id}`) }
            );
          }}
        >
          <div className="space-y-1.5 sm:col-span-2">
            <Label htmlFor="new-card-account">{c.account}</Label>
            <select
              id="new-card-account"
              value={accountId}
              required
              onChange={(e) => setAccountId(e.target.value)}
              className="h-8 w-full rounded-lg border bg-background px-2 text-sm"
            >
              <option value="" disabled>
                {t.accounts.editor.choose}
              </option>
              {payers.map((a) => (
                <option key={a.id} value={a.id}>
                  {a.bankName} · {accountLabel(a)} · {a.ibanMasked ?? t.accounts.noIban}
                </option>
              ))}
            </select>
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="new-card-name">{c.name}</Label>
            <Input id="new-card-name" value={name} maxLength={200} required onChange={(e) => setName(e.target.value)} />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="new-card-text">{c.text}</Label>
            <Input
              id="new-card-text"
              value={text}
              minLength={3}
              maxLength={100}
              required
              onChange={(e) => setText(e.target.value)}
            />
            <p className="text-xs text-muted-foreground">{c.textHint}</p>
          </div>
          <div className="space-y-2 sm:col-span-2">
            <ErrorNotice error={create.error} />
            <div className="flex gap-2">
              <Button type="submit" disabled={create.isPending}>
                {c.create}
              </Button>
              <Button type="button" variant="outline" onClick={() => setOpen(false)}>
                {t.accounts.editor.cancel}
              </Button>
            </div>
          </div>
        </form>
      </CardContent>
    </Card>
  );
}
