import { Link, useParams } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useCard } from '@/hooks/data/cards';
import { formatDate } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { isGuid } from '@/lib/utils';
import { NotFoundPage } from '@/pages/not-found/not-found-page';
import { CardCharges } from './card-charges';
import { CardSettings } from './card-settings';
import { StatementImport } from './statement-import';

export function CardPage() {
  const { id } = useParams();
  // An address that is not an id never reaches the API.
  return isGuid(id) ? <CardDetail key={id} id={id as string} /> : <NotFoundPage />;
}

function CardDetail({ id }: { id: string }) {
  const t = useT();
  const { data: card, error, isPending } = useCard(id);

  if (isPending) return <Skeleton className="h-32 w-full" />;
  if (!card) return <ErrorNotice error={error} />;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">{card.name}</h1>
        <Button variant="outline" size="sm" asChild>
          <Link to={`/transactions?accountId=${card.id}`}>{t.accounts.movements}</Link>
        </Button>
      </div>
      <p className="text-sm text-muted-foreground">
        {card.firstMovement && card.lastMovement
          ? t.cards.holds(card.movements, formatDate(card.firstMovement), formatDate(card.lastMovement))
          : t.cards.empty}
      </p>

      <Card>
        <CardHeader>
          <CardTitle>{t.cards.import.title}</CardTitle>
          <CardDescription>{t.cards.import.description}</CardDescription>
        </CardHeader>
        <CardContent>
          <StatementImport cardId={card.id} currency={card.currency} />
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>{t.cards.charges.title}</CardTitle>
          <CardDescription>{t.cards.charges.description}</CardDescription>
        </CardHeader>
        <CardContent>
          <CardCharges charges={card.charges} currency={card.currency} />
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>{t.cards.settings.title}</CardTitle>
        </CardHeader>
        <CardContent>
          {/* Keyed by what the server holds, so an import that sets the dates shows them. */}
          <CardSettings key={`${card.purchasesFrom}-${card.chargesIgnoredFrom}`} card={card} />
        </CardContent>
      </Card>
    </div>
  );
}
