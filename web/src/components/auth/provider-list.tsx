import { ProviderButton } from '@/components/auth/provider-buttons';
import { Skeleton } from '@/components/ui/skeleton';
import { useAvailableProviders } from '@/hooks/data/session';

/** The "Continue with" buttons of the providers that are configured here; a provider that is not set up is not shown. */
export function ProviderList({ returnUrl }: { returnUrl?: string }) {
  const { data: providers, isPending } = useAvailableProviders();

  if (isPending) return <Skeleton className="h-10 w-full" />;
  if (!providers || providers.length === 0) {
    return <p className="text-sm text-muted-foreground">Signing in is not available right now.</p>;
  }

  return (
    <div className="space-y-3">
      {providers.map((provider) => (
        <ProviderButton key={provider} provider={provider} returnUrl={returnUrl} />
      ))}
    </div>
  );
}
