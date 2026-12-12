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
          <p>You need an active connector of your own before connecting a bank.</p>
          <Button asChild>
            <Link to="/connectors/new">Create a connector</Link>
          </Button>
        </AlertDescription>
      </Alert>
    );
  }

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-semibold tracking-tight">Connect a bank</h1>
      <Card>
        <CardHeader>
          <CardTitle>Bank</CardTitle>
          <CardDescription>
            You will sign in at your bank, which asks you to confirm sharing your accounts. We never see your bank
            password.
          </CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          <div className="grid gap-3 sm:grid-cols-3">
            <div className="space-y-1.5">
              <Label htmlFor="connector">Connector</Label>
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
                    {c.name} — {c.accountsFree} free
                  </option>
                ))}
              </select>
            </div>
            <div className="space-y-1.5">
              <Label htmlFor="country">Country</Label>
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
              <Label htmlFor="bank-search">Search</Label>
              <Input id="bank-search" value={search} onChange={(event) => setSearch(event.target.value)} />
            </div>
          </div>
          <div className="flex gap-4 text-sm">
            <label className="flex items-center gap-2">
              <input type="radio" name="psu" checked={personal} onChange={() => setPersonal(true)} />
              Personal
            </label>
            <label className="flex items-center gap-2">
              <input type="radio" name="psu" checked={!personal} onChange={() => setPersonal(false)} />
              Business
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
          {aspsps.data && shown.length === 0 && <p className="text-sm text-muted-foreground">No bank matches.</p>}

          {selected && existing && (
            <Alert>
              <AlertDescription className="space-y-2">
                <p>
                  You already connected {selected.name} through {connector?.name}. Reconnect it instead of creating a
                  second connection.
                </p>
                <Button disabled={reconnect.isPending} onClick={() => reconnect.mutate(existing.id, { onSuccess: go })}>
                  Reconnect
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
              Continue to {selected.name}
            </Button>
          )}
          <ErrorNotice error={start.error ?? reconnect.error} />
          {session?.user && (
            <p className="text-xs text-muted-foreground">
              Consent is valid for the longest period the bank allows; you will be asked to reconnect before it ends.
            </p>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
