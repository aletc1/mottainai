import { useState } from 'react';
import { useNavigate } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { useDeleteCard, useUpdateCard, type ImportedCard } from '@/hooks/data/cards';
import { useT } from '@/lib/i18n/use-t';

/** How the card's bill is recognised and from when, and removing the card. Deleting asks twice, in the page: no browser dialog. */
export function CardSettings({ card }: { card: ImportedCard }) {
  const t = useT();
  const c = t.cards.settings;
  const navigate = useNavigate();
  const update = useUpdateCard(card.id);
  const remove = useDeleteCard(card.id);
  const [name, setName] = useState(card.name);
  const [text, setText] = useState(card.settlementText);
  const [purchasesFrom, setPurchasesFrom] = useState(card.purchasesFrom ?? '');
  const [ignoredFrom, setIgnoredFrom] = useState(card.chargesIgnoredFrom ?? '');
  const [confirming, setConfirming] = useState(false);

  return (
    <form
      className="grid gap-3 sm:grid-cols-2"
      onSubmit={(event) => {
        event.preventDefault();
        update.mutate({
          name,
          settlementText: text,
          purchasesFrom: purchasesFrom || null,
          chargesIgnoredFrom: ignoredFrom || null
        });
      }}
    >
      <div className="space-y-1.5">
        <Label htmlFor="card-name">{t.cards.add.name}</Label>
        <Input id="card-name" value={name} maxLength={200} required onChange={(e) => setName(e.target.value)} />
      </div>
      <div className="space-y-1.5">
        <Label htmlFor="card-text">{t.cards.add.text}</Label>
        <Input
          id="card-text"
          value={text}
          minLength={3}
          maxLength={100}
          required
          onChange={(e) => setText(e.target.value)}
        />
      </div>
      <div className="space-y-1.5">
        <Label htmlFor="card-from">{t.cards.import.purchasesFrom}</Label>
        <Input id="card-from" type="date" value={purchasesFrom} onChange={(e) => setPurchasesFrom(e.target.value)} />
      </div>
      <div className="space-y-1.5">
        <Label htmlFor="card-ignored">{t.cards.import.ignoredFrom}</Label>
        <Input id="card-ignored" type="date" value={ignoredFrom} onChange={(e) => setIgnoredFrom(e.target.value)} />
      </div>
      <div className="space-y-2 sm:col-span-2">
        <ErrorNotice error={update.error ?? remove.error} />
        <div className="flex flex-wrap gap-2">
          <Button type="submit" disabled={update.isPending}>
            {c.save}
          </Button>
          <Button
            type="button"
            variant={confirming ? 'destructive' : 'ghost'}
            disabled={remove.isPending}
            onClick={() => {
              if (!confirming) setConfirming(true);
              else remove.mutate(undefined, { onSuccess: () => navigate('/accounts') });
            }}
          >
            {confirming ? c.deleteConfirm : c.delete}
          </Button>
        </div>
        {confirming && <p className="text-sm text-muted-foreground">{c.deleteNote}</p>}
      </div>
    </form>
  );
}
