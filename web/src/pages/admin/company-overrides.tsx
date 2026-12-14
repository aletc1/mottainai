import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
  useClearInstrumentClassification,
  useSetInstrumentClassification,
  useSetInstrumentIssuer
} from '@/hooks/data/market-admin';
import { useT } from '@/lib/i18n/use-t';
import { isMarketKey } from '@/lib/market';

/** The administrator's two corrections of a company: its sector (a person's choice beats every source) and its issuer (which groups the share classes). */
export function CompanyOverrides() {
  const t = useT();
  const a = t.market.admin.overrides;
  const setSector = useSetInstrumentClassification();
  const clearSector = useClearInstrumentClassification();
  const setIssuer = useSetInstrumentIssuer();
  const [key, setKey] = useState('');
  const [sector, setSectorKey] = useState<string>('industrials');
  const [lei, setLei] = useState('');
  const [sameAs, setSameAs] = useState('');
  const valid = isMarketKey(key.trim());
  const sectors = t.market.sectors as Record<string, string>;
  // The dictionary has exactly the taxonomy's sectors (a test keeps it so): it is the list.
  const sectorKeys = Object.keys(sectors);

  return (
    <div className="space-y-2">
      <h3 className="text-sm font-medium">{a.title}</h3>
      <div className="flex flex-wrap items-end gap-3">
        <label className="space-y-1 text-xs">
          {a.key}
          <Input className="h-8 w-44" value={key} maxLength={12} onChange={(event) => setKey(event.target.value)} />
        </label>
        <label className="space-y-1 text-xs">
          {a.sector}
          <select
            className="block rounded-md border bg-background px-2 py-1 text-sm"
            value={sector}
            onChange={(event) => setSectorKey(event.target.value)}
          >
            {sectorKeys.map((value) => (
              <option key={value} value={value}>
                {sectors[value] ?? value}
              </option>
            ))}
          </select>
        </label>
        <Button
          size="sm"
          variant="outline"
          disabled={!valid || setSector.isPending}
          onClick={() => setSector.mutate({ key: key.trim(), sectorKey: sector })}
        >
          {a.setSector}
        </Button>
        <Button
          size="sm"
          variant="outline"
          disabled={!valid || clearSector.isPending}
          onClick={() => clearSector.mutate({ key: key.trim() })}
        >
          {a.clearSector}
        </Button>
      </div>
      <div className="flex flex-wrap items-end gap-3">
        <label className="space-y-1 text-xs">
          {a.lei}
          <Input className="h-8 w-52" value={lei} maxLength={20} onChange={(event) => setLei(event.target.value)} />
        </label>
        <Button
          size="sm"
          variant="outline"
          disabled={!valid || lei.trim().length !== 20 || setIssuer.isPending}
          onClick={() => setIssuer.mutate({ key: key.trim(), lei: lei.trim() })}
        >
          {a.setIssuer}
        </Button>
        <label className="space-y-1 text-xs">
          {a.sameAs}
          <Input
            className="h-8 w-44"
            value={sameAs}
            maxLength={12}
            onChange={(event) => setSameAs(event.target.value)}
          />
        </label>
        <Button
          size="sm"
          variant="outline"
          disabled={!valid || !isMarketKey(sameAs.trim()) || setIssuer.isPending}
          onClick={() => setIssuer.mutate({ key: key.trim(), sameAsKey: sameAs.trim() })}
        >
          {a.setIssuer}
        </Button>
        <Button
          size="sm"
          variant="ghost"
          disabled={!valid || setIssuer.isPending}
          onClick={() => setIssuer.mutate({ key: key.trim() })}
        >
          {a.clearIssuer}
        </Button>
      </div>
      <ErrorNotice error={setSector.error ?? clearSector.error ?? setIssuer.error} />
      {(setSector.isSuccess || clearSector.isSuccess || setIssuer.isSuccess) && (
        <p className="text-sm text-muted-foreground">{a.done}</p>
      )}
    </div>
  );
}
