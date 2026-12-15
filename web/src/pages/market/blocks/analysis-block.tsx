import { useState } from 'react';
import { Link } from 'react-router';
import { CopyField } from '@/components/copy-field';
import { ErrorNotice } from '@/components/error-notice';
import { Modal } from '@/components/modal';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import {
  useDeleteInstrumentAnalysis,
  useInstrumentAnalysis,
  type AnalysisContext,
  type AnalysisMark,
  type AnalysisTextSection,
  type SavedAnalysis
} from '@/hooks/data/market';
import { formatDate, formatDay } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { PlainMarkdown } from '@/lib/plain-markdown';
import { BlockCard } from '@/pages/market/blocks/block-card';

const SECTIONS: AnalysisTextSection[] = [
  'summary',
  'performanceAndRisk',
  'income',
  'whatToWatch',
  'openQuestions',
  'businessModel',
  'moat',
  'growthRunway',
  'capitalAllocation',
  'risks'
];

/** What a mark may say; anything else the server stored is not shown. */
const MARKS: AnalysisMark[] = ['evidence', 'concern', 'unclear'];

/** The date the data the analysis saw is from: the last day of history it had, else when its quote was fetched, else when it was saved. */
function appDataDate(analysis: SavedAnalysis): string {
  const context: AnalysisContext = analysis.context ?? {};
  if (context.history?.to) return formatDate(context.history.to);
  if (context.quote?.fetchedAt) return formatDay(context.quote.fetchedAt);
  return formatDay(analysis.createdAt);
}

/**
 * "Claude's analysis" (INV-2): what the family's own Claude saved over MCP, shown as text with who saved it and the date of the data. There is nothing here that writes one:
 * the empty state teaches the instruction to give Claude. Texts are rendered by `PlainMarkdown`, never as HTML.
 */
export function AnalysisBlock({
  instrumentKey,
  name,
  reference
}: {
  instrumentKey: string;
  name: string;
  reference: string;
}) {
  const t = useT();
  const a = t.market.analysis;
  const [selected, setSelected] = useState<number | null>(null);
  const [confirming, setConfirming] = useState(false);
  const query = useInstrumentAnalysis(instrumentKey, selected);
  const remove = useDeleteInstrumentAnalysis(instrumentKey);
  const instruction = a.instruction(name, reference);

  const copyField = (
    <CopyField label={a.instructionLabel} value={instruction} copyLabel={a.copy} copiedLabel={a.copied} />
  );

  if (query.isPending) {
    return (
      <BlockCard title={a.title} info={a.info}>
        <Skeleton className="h-24 w-full" aria-label={a.loading} />
      </BlockCard>
    );
  }
  if (query.isError) {
    return (
      <BlockCard title={a.title} info={a.info}>
        <ErrorNotice error={query.error} />
      </BlockCard>
    );
  }

  const { analysis, versions } = query.data;
  if (!analysis) {
    return (
      <BlockCard title={a.title} info={a.info}>
        <div className="space-y-3">
          <p className="text-sm">{a.emptyLead}</p>
          {copyField}
          <p className="text-xs text-muted-foreground">
            {a.connectBefore}
            <span className="font-medium">{`${window.location.origin}/mcp`}</span>
            {a.connectAfter}
            <Link to="/account" className="underline underline-offset-4">
              {a.connectedApps}
            </Link>
            .
          </p>
        </div>
      </BlockCard>
    );
  }

  const latest = versions[0]?.version;
  const older = versions.filter((v) => v.version !== analysis.version);

  return (
    <BlockCard title={a.title} info={a.info}>
      <div className="space-y-4">
        {analysis.outOfDate && (
          <Alert>
            <AlertDescription className="space-y-2">
              <p>{analysis.outOfDateReason === 'class-changed' ? a.outOfDateClass : a.outOfDateAge}</p>
              {copyField}
            </AlertDescription>
          </Alert>
        )}

        {selected !== null && selected !== latest && (
          <p className="text-sm text-muted-foreground">
            {a.viewing(analysis.version)}{' '}
            <button type="button" className="underline underline-offset-4" onClick={() => setSelected(null)}>
              {a.backToLatest}
            </button>
          </p>
        )}

        <div className="space-y-1 text-xs text-muted-foreground">
          <p>{a.savedBy(analysis.savedBy, analysis.client, formatDay(analysis.createdAt))}</p>
          <p>{a.appData(appDataDate(analysis))}</p>
        </div>

        {SECTIONS.filter((section) => analysis.sections[section]).map((section) => {
          const mark = analysis.sections[`${section}Mark` as keyof typeof analysis.sections] as
            AnalysisMark | undefined;
          return (
            <section key={section} className="space-y-1">
              <h3 className="text-sm font-medium">{a.sections[section]}</h3>
              {mark && MARKS.includes(mark) && <p className="text-xs text-muted-foreground">{a.marks[mark]}</p>}
              <PlainMarkdown text={analysis.sections[section] ?? ''} />
            </section>
          );
        })}

        <p className="text-xs text-muted-foreground">{a.note}</p>

        {older.length > 0 && (
          <div className="space-y-1">
            <h3 className="text-sm font-medium">{a.versions}</h3>
            <ul className="divide-y rounded-lg border text-sm">
              {older.map((version) => (
                <li key={version.version}>
                  <button
                    type="button"
                    onClick={() => setSelected(version.version === latest ? null : version.version)}
                    className="flex w-full flex-wrap items-center justify-between gap-2 px-3 py-2 text-left hover:bg-muted/50"
                  >
                    <span>{a.version(version.version, formatDay(version.createdAt))}</span>
                    <span className="text-xs text-muted-foreground">
                      {a.savedBy(version.savedBy, version.client, formatDay(version.createdAt))}
                      {version.outOfDate ? ` · ${a.outOfDateTag}` : ''}
                    </span>
                  </button>
                </li>
              ))}
            </ul>
          </div>
        )}

        <ErrorNotice error={remove.error} />
        <div>
          <Button variant="outline" size="sm" onClick={() => setConfirming(true)}>
            {a.delete}
          </Button>
        </div>
      </div>

      {confirming && (
        <Modal title={a.deleteTitle(analysis.version)} onClose={() => setConfirming(false)}>
          <p className="text-sm">{a.deleteBody}</p>
          <div className="flex justify-end gap-2">
            <Button variant="outline" onClick={() => setConfirming(false)}>
              {a.cancel}
            </Button>
            <Button
              variant="destructive"
              disabled={remove.isPending}
              onClick={() =>
                remove.mutate(analysis.version, {
                  onSuccess: () => {
                    setConfirming(false);
                    setSelected(null);
                  }
                })
              }
            >
              {a.deleteConfirm}
            </Button>
          </div>
        </Modal>
      )}
    </BlockCard>
  );
}
