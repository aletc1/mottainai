import { useState } from 'react';
import { Link } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Skeleton } from '@/components/ui/skeleton';
import {
  useAspsps,
  useBankConnections,
  useReconnectBankConnection,
  useStartBankConnection,
  type Aspsp
} from '@/hooks/data/banks';
import { useConnectors } from '@/hooks/data/connectors';
import { useSession } from '@/hooks/data/session';
import { useT } from '@/lib/i18n/use-t';

const countries = [
  'ES',
  'PT',
  'FR',
  'DE',
  'IT',
  'NL',
  'BE',
  'IE',
  'FI',
  'DK',
  'SE',
  'NO',
  'LT',
  'LV',
  'EE',
  'PL',
  'AT'
];

/** Pick a country, a bank and one of your active connectors, then go to the bank. Connecting the same bank again through the same connector is a reconnection. */
export function ConnectPage() {
  const t = useT().banks.connect;
  const { data: session } = useSession();
  const { data: connectors, isPending } = useConnectors();
  const { data: connections } = useBankConnections();
  const start = useStartBankConnection();
  const reconnect = useReconnectBankConnection();

  const mine = connectors?.filter((c) => c.isMine && c.status === 'Active') ?? [];
  const [connectorChoice, setConnectorChoice] = useState('');
  const [country, setCountry] = useState('ES');
  const [search, setSearch] = useState('');
  const [personal, setPersonal] = useState(true);
  const [selected, setSelected] = useState<Aspsp | null>(null);

  const connectorId = connectorChoice || mine[0]?.id;
  const connector = mine.find((c) => c.id === connectorId);
  const aspsps = useAspsps(connectorId, country);
  const shown = (aspsps.data ?? [])
    .filter((a) => a.psuTypes.length === 0 || a.psuTypes.includes(personal ? 'personal' : 'business'))
    .filter((a) => a.name.toLowerCase().includes(search.trim().toLowerCase()));

  const existing = selected
    ? connections?.find(
        (c) =>
          c.isMine &&
          c.connectorId === connectorId &&
          c.aspspName === selected.name &&
          c.aspspCountry === selected.country &&
          c.status !== 'Revoked'
      )
    : undefined;

  const go = ({ redirectUrl }: { redirectUrl: string }) => window.location.assign(redirectUrl);

  if (isPending) return <Skeleton className="h-40 w-full" />;

  if (mine.length === 0) {
    return (
      <Alert>
        <AlertDescription className="space-y-2">
          <p>{t.needConnector}</p>
          <Button asChild>
            <Link to="/connectors/new">{t.createConnector}</Link>
          </Button>
        </AlertDescription>
      </Alert>
    );
  }

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-semibold tracking-tight">{t.title}</h1>
      <Card>
        <CardHeader>
          <CardTitle>{t.bankTitle}</CardTitle>
          <CardDescription>{t.bankDescription}</CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          <div className="grid gap-3 sm:grid-cols-3">
            <div className="space-y-1.5">
              <Label htmlFor="connector">{t.connector}</Label>
              <select
                id="connector"
                value={connectorId}
                onChange={(event) => {
                  setConnectorChoice(event.target.value);
                  setSelected(null);
                }}
                className="h-8 w-full rounded-lg border bg-background px-2 text-sm"
              >
                {mine.map((c) => (
                  <option key={c.id} value={c.id}>
                    {t.connectorOption(c.name, c.accountsFree)}
                  </option>
                ))}
              </select>
            </div>
            <div className="space-y-1.5">
              <Label htmlFor="country">{t.country}</Label>
              <select
                id="country"
                value={country}
                onChange={(event) => {
                  setCountry(event.target.value);
                  setSelected(null);
                }}
                className="h-8 w-full rounded-lg border bg-background px-2 text-sm"
              >
                {countries.map((c) => (
                  <option key={c} value={c}>
                    {c}
                  </option>
                ))}
              </select>
            </div>
            <div className="space-y-1.5">
              <Label htmlFor="bank-search">{t.search}</Label>
              <Input id="bank-search" value={search} onChange={(event) => setSearch(event.target.value)} />
            </div>
          </div>
          <div className="flex gap-4 text-sm">
            <label className="flex items-center gap-2">
              <input type="radio" name="psu" checked={personal} onChange={() => setPersonal(true)} />
              {t.personal}
            </label>
            <label className="flex items-center gap-2">
              <input type="radio" name="psu" checked={!personal} onChange={() => setPersonal(false)} />
              {t.business}
            </label>
          </div>

          <ErrorNotice error={aspsps.error} />
          {aspsps.isPending && <Skeleton className="h-24 w-full" />}
          <ul className="grid max-h-80 gap-2 overflow-y-auto sm:grid-cols-2">
            {shown.map((bank) => (
              <li key={bank.name}>
                <button
                  type="button"
                  onClick={() => setSelected(bank)}
                  aria-pressed={selected?.name === bank.name}
                  className={`flex w-full items-center gap-2 rounded-lg border p-2 text-left text-sm hover:bg-muted ${selected?.name === bank.name ? 'border-primary bg-muted' : ''}`}
                >
                  {bank.logoUrl && <img src={bank.logoUrl} alt="" className="size-6 object-contain" loading="lazy" />}
                  {bank.name}
                </button>
              </li>
            ))}
          </ul>
          {aspsps.data && shown.length === 0 && <p className="text-sm text-muted-foreground">{t.noMatch}</p>}

          {selected && existing && (
            <Alert>
              <AlertDescription className="space-y-2">
                <p>{t.alreadyConnected(selected.name, connector?.name)}</p>
                <Button disabled={reconnect.isPending} onClick={() => reconnect.mutate(existing.id, { onSuccess: go })}>
                  {t.reconnect}
                </Button>
              </AlertDescription>
            </Alert>
          )}
          {selected && !existing && (
            <Button
              disabled={start.isPending || !connectorId}
              onClick={() =>
                start.mutate(
                  {
                    connectorId: connectorId as string,
                    aspspName: selected.name,
                    country: selected.country,
                    psuType: personal ? 'personal' : 'business'
                  },
                  { onSuccess: go }
                )
              }
            >
              {t.continueTo(selected.name)}
            </Button>
          )}
          <ErrorNotice error={start.error ?? reconnect.error} />
          {session?.user && <p className="text-xs text-muted-foreground">{t.consentNote}</p>}
        </CardContent>
      </Card>
    </div>
  );
}
