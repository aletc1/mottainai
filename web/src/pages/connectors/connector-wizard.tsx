import { Download } from 'lucide-react';
import { useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { CopyField } from '@/components/copy-field';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Skeleton } from '@/components/ui/skeleton';
import {
  useConnectors,
  useConnectorSetup,
  useCreateConnector,
  useCreateConnectorKey,
  useImportConnectorKey,
  useValidateConnector,
  type Connector
} from '@/hooks/data/connectors';

const steps = ['Name and capacity', 'Key', 'Enable Banking', 'Application ID'];

function Stepper({ current }: { current: number }) {
  return (
    <ol className="flex flex-wrap gap-2 text-sm" aria-label="Steps">
      {steps.map((label, index) => (
        <li
          key={label}
          aria-current={index === current ? 'step' : undefined}
          className={index === current ? 'font-semibold' : 'text-muted-foreground'}
        >
          {index + 1}. {label}
          {index < steps.length - 1 ? ' ›' : ''}
        </li>
      ))}
    </ol>
  );
}

function NameStep({ onCreated }: { onCreated: (connector: Connector) => void }) {
  const setup = useConnectorSetup();
  const create = useCreateConnector();
  const [name, setName] = useState('');
  const [capacity, setCapacity] = useState('');

  return (
    <Card>
      <CardHeader>
        <CardTitle>Name and capacity</CardTitle>
        <CardDescription>
          The capacity is how many bank accounts the connector may read (Enable Banking limits it per application).
        </CardDescription>
      </CardHeader>
      <CardContent>
        <form
          className="grid gap-3 sm:grid-cols-[1fr_8rem_auto] sm:items-end"
          onSubmit={(event) => {
            event.preventDefault();
            create.mutate(
              { name: name.trim(), capacity: capacity ? Number(capacity) : null },
              { onSuccess: onCreated }
            );
          }}
        >
          <div className="space-y-1.5">
            <Label htmlFor="connector-name">Name</Label>
            <Input
              id="connector-name"
              value={name}
              onChange={(event) => setName(event.target.value)}
              required
              maxLength={100}
            />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="connector-capacity">Capacity</Label>
            <Input
              id="connector-capacity"
              type="number"
              min={1}
              max={100}
              value={capacity}
              placeholder={String(setup.data?.defaultCapacity ?? 5)}
              onChange={(event) => setCapacity(event.target.value)}
            />
          </div>
          <Button type="submit" disabled={create.isPending || name.trim().length === 0}>
            Continue
          </Button>
        </form>
        <div className="mt-3">
          <ErrorNotice error={create.error} />
        </div>
      </CardContent>
    </Card>
  );
}

function KeyStep({ connector }: { connector: Connector }) {
  const generate = useCreateConnectorKey();
  const importKey = useImportConnectorKey();
  const [file, setFile] = useState<File | null>(null);

  return (
    <Card>
      <CardHeader>
        <CardTitle>Key</CardTitle>
        <CardDescription>
          The key proves to the banks that requests come from you. We recommend generating it in our vault: it can never
          be read back, not even by us.
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        <Button onClick={() => generate.mutate(connector.id)} disabled={generate.isPending || importKey.isPending}>
          Generate the key in our vault (recommended)
        </Button>
        <ErrorNotice error={generate.error} />

        <details className="rounded-lg border p-3">
          <summary className="cursor-pointer text-sm font-medium">I already have a private key</summary>
          <div className="mt-3 space-y-3">
            <p className="text-sm text-muted-foreground">
              Upload the private key (PEM) you already registered in Enable Banking. It is kept in the vault and the
              file is not stored anywhere else.
            </p>
            <Input
              type="file"
              accept=".pem,.key,text/plain"
              aria-label="Private key file"
              onChange={(event) => setFile(event.target.files?.[0] ?? null)}
            />
            <Button
              variant="outline"
              disabled={!file || importKey.isPending || generate.isPending}
              onClick={() => file && importKey.mutate({ id: connector.id, file })}
            >
              Import the key
            </Button>
            <ErrorNotice error={importKey.error} />
          </div>
        </details>
      </CardContent>
    </Card>
  );
}

function InstructionsStep({ connector }: { connector: Connector }) {
  const setup = useConnectorSetup();

  return (
    <Card>
      <CardHeader>
        <CardTitle>Register the connector in Enable Banking</CardTitle>
        <CardDescription>Do this once in the Enable Banking Control Panel.</CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        <ol className="list-decimal space-y-4 pl-5 text-sm">
          <li className="space-y-2">
            Download the public certificate of this connector.
            <div>
              <Button variant="outline" asChild>
                <a href={`/api/connectors/${connector.id}/certificate`} download>
                  <Download />
                  Download certificate (.pem)
                </a>
              </Button>
            </div>
          </li>
          <li>
            Sign in at the Enable Banking Control Panel, create a new <strong>production</strong> application and choose
            “upload your own public key”. Upload the file you just downloaded.
          </li>
          <li className="space-y-2">
            Add these redirect URLs exactly as they are:
            {setup.isPending && <Skeleton className="h-9 w-full" />}
            {setup.data?.redirectUrls.map((url) => (
              <CopyField key={url} label="Redirect URL" value={url} />
            ))}
          </li>
          <li>
            Activate the application. Enable Banking then shows its Application ID: you paste it in the next step.
          </li>
        </ol>
      </CardContent>
    </Card>
  );
}

function ApplicationStep({ connector, onDone }: { connector: Connector; onDone: () => void }) {
  const validate = useValidateConnector();
  const [applicationId, setApplicationId] = useState('');

  return (
    <Card>
      <CardHeader>
        <CardTitle>Application ID</CardTitle>
        <CardDescription>We check it with Enable Banking, signing the request with the connector key.</CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        <form
          className="flex flex-wrap items-end gap-2"
          onSubmit={(event) => {
            event.preventDefault();
            validate.mutate({ id: connector.id, applicationId: applicationId.trim() }, { onSuccess: onDone });
          }}
        >
          <div className="min-w-64 flex-1 space-y-1.5">
            <Label htmlFor="application-id">Application ID</Label>
            <Input
              id="application-id"
              value={applicationId}
              onChange={(event) => setApplicationId(event.target.value)}
              autoComplete="off"
              spellCheck={false}
              required
            />
          </div>
          <Button type="submit" disabled={validate.isPending || applicationId.trim().length === 0}>
            Validate
          </Button>
        </form>
        <ErrorNotice error={validate.error} />
      </CardContent>
    </Card>
  );
}

/** The four steps of creating a connector. The connector's own status says where it stands, so a person can leave and come back with `?id=`. */
export function ConnectorWizard() {
  const [params, setParams] = useSearchParams();
  const navigate = useNavigate();
  const { data: connectors, isPending } = useConnectors();
  const id = params.get('id');
  const connector = connectors?.find((c) => c.id === id && c.isMine);

  if (id && isPending) return <Skeleton className="h-40 w-full" />;

  let step = 0;
  if (connector?.status === 'PendingKey') step = 1;
  if (connector?.status === 'PendingValidation') step = 2;
  if (connector?.status === 'Active') step = 4;

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-semibold tracking-tight">New connector</h1>
      <Stepper current={Math.min(step, 3)} />

      {step === 0 && <NameStep onCreated={(created) => setParams({ id: created.id }, { replace: true })} />}
      {step === 1 && connector && <KeyStep connector={connector} />}
      {step === 2 && connector && (
        <>
          <InstructionsStep connector={connector} />
          <ApplicationStep connector={connector} onDone={() => undefined} />
        </>
      )}
      {step === 4 && connector && (
        <Alert>
          <AlertDescription className="space-y-3">
            <p>
              <strong>{connector.name}</strong> is active: Enable Banking accepted the application and the redirect URL
              is registered.
            </p>
            <div className="flex gap-2">
              <Button asChild>
                <Link to="/banks/connect">Connect a bank</Link>
              </Button>
              <Button variant="outline" onClick={() => void navigate('/connectors')}>
                Back to connectors
              </Button>
            </div>
          </AlertDescription>
        </Alert>
      )}
      {id && !connector && !isPending && (
        <Alert variant="destructive">
          <AlertDescription>That connector is not yours or does not exist.</AlertDescription>
        </Alert>
      )}
    </div>
  );
}
