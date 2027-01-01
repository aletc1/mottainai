import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { useImportStatement } from '@/hooks/data/cards';
import { formatDate, formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { CardCharges } from './card-charges';

/** Choose a file, see what it would add (and from when), then import it. The two dates are proposed by the file and can be changed before saving. */
export function StatementImport({ cardId, currency }: { cardId: string; currency: string }) {
  const t = useT();
  const c = t.cards.import;
  const upload = useImportStatement(cardId);
  const [file, setFile] = useState<File | null>(null);
  const [purchasesFrom, setPurchasesFrom] = useState('');
  const [ignoredFrom, setIgnoredFrom] = useState('');
  const result = upload.data;

  function send(save: boolean, dates = { purchasesFrom, ignoredFrom }) {
    if (!file) return;
    upload.mutate(
      { file, purchasesFrom: dates.purchasesFrom, chargesIgnoredFrom: dates.ignoredFrom, save },
      {
        onSuccess: (answer) => {
          setPurchasesFrom(answer.purchasesFrom);
          setIgnoredFrom(answer.chargesIgnoredFrom);
        }
      }
    );
  }

  return (
    <div className="space-y-3">
      <div className="space-y-1.5">
        <Label htmlFor="statement-file">{c.file}</Label>
        <Input
          id="statement-file"
          type="file"
          accept=".xls,.xlsx"
          onChange={(event) => {
            setFile(event.target.files?.[0] ?? null);
            setPurchasesFrom('');
            setIgnoredFrom('');
            upload.reset();
          }}
        />
        <p className="text-xs text-muted-foreground">{c.hint}</p>
      </div>
      <Button variant="outline" disabled={!file || upload.isPending} onClick={() => send(false)}>
        {c.preview}
      </Button>
      <ErrorNotice error={upload.error} />

      {result && (
        <div className="space-y-3" aria-live="polite">
          <p className="text-sm font-medium">
            {result.saved ? c.saved(result.new) : c.summary(result.new, result.alreadyPresent, result.skipped)}
          </p>
          <p className="text-sm text-muted-foreground">
            {c.range(formatDate(result.firstDate), formatDate(result.lastDate))} ·{' '}
            {c.totals(formatMoney(result.purchases, currency), formatMoney(result.refunds, currency))}
          </p>
          {!result.billFound && (
            <Alert variant="destructive">
              <AlertDescription>{c.noBill}</AlertDescription>
            </Alert>
          )}
          {!result.fits && (
            <Alert variant="destructive">
              <AlertDescription>{c.doesNotFit}</AlertDescription>
            </Alert>
          )}
          {!result.saved && (
            <>
              <div className="grid gap-3 sm:grid-cols-2">
                <div className="space-y-1.5">
                  <Label htmlFor="statement-from">{c.purchasesFrom}</Label>
                  <Input
                    id="statement-from"
                    type="date"
                    value={purchasesFrom}
                    onChange={(event) => setPurchasesFrom(event.target.value)}
                  />
                </div>
                <div className="space-y-1.5">
                  <Label htmlFor="statement-ignored">{c.ignoredFrom}</Label>
                  <Input
                    id="statement-ignored"
                    type="date"
                    value={ignoredFrom}
                    onChange={(event) => setIgnoredFrom(event.target.value)}
                  />
                </div>
              </div>
              <p className="text-xs text-muted-foreground">{c.datesHint}</p>
              <div className="flex flex-wrap gap-2">
                <Button variant="outline" disabled={upload.isPending} onClick={() => send(false)}>
                  {c.recheck}
                </Button>
                <Button disabled={upload.isPending} onClick={() => send(true)}>
                  {c.confirm}
                </Button>
              </div>
            </>
          )}
          <CardCharges charges={result.charges} currency={currency} />
        </div>
      )}
    </div>
  );
}
