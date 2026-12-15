import { Link2 } from 'lucide-react';
import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import {
  useInstrumentAnalysis,
  useInstrumentChecks,
  type CheckLevel,
  type CheckLine,
  type CheckQuestion,
  type PageBlock
} from '@/hooks/data/market';
import { formatDateTime, formatDay } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { formatRatio } from '@/lib/market';
import { buildFacts, buildOrderFacts, type CheckFacts } from '@/pages/market/checks/check-facts';
import { CheckLevelMark } from '@/pages/market/checks/check-level';
import { ChecklistView } from '@/pages/market/checks/checklist-view';
import { claudeItemsOf } from '@/pages/market/checks/claude-items';
import { BlockCard } from '@/pages/market/blocks/block-card';

const QUESTIONS: CheckQuestion[] = ['expensive', 'business', 'growth', 'debt', 'risk', 'data'];

/** Alerts first, then warnings, what is merely information, what is fine, and what is not known last. */
const SEVERITY: CheckLevel[] = ['Alert', 'Warn', 'Info', 'Ok', 'NoData', 'NotApplicable'];

/** Folded away by default: what is fine, and what is not known or does not apply. The two are always counted apart, since a missing figure is never a good one. */
const COLLAPSIBLE: CheckLevel[] = ['Ok', 'NoData', 'NotApplicable'];

/** How many lines of a list are fine, how many have no data and how many do not apply: three counts, as the summary keeps "does not apply" out of "no data". */
function tally(lines: CheckLine[]) {
  const count = (level: CheckLevel) => lines.filter((line) => line.level === level).length;
  return { ok: count('Ok'), noData: count('NoData'), notApplicable: count('NotApplicable') };
}

const sum = (counts: ReturnType<typeof tally>) => counts.ok + counts.noData + counts.notApplicable;

/** The block of the page that shows the figure behind a check, so a line can lead to it. */
const SOURCE_BLOCK: Record<string, PageBlock> = {
  'pe-band': 'annualAccounts',
  peg: 'annualAccounts',
  'p-fcf': 'annualAccounts',
  roic: 'annualAccounts',
  'roic-years': 'annualAccounts',
  roe: 'annualAccounts',
  'net-margin': 'annualAccounts',
  'revenue-cagr': 'annualAccounts',
  'eps-cagr': 'annualAccounts',
  'fcf-per-share-cagr': 'annualAccounts',
  'sales-vs-profit': 'annualAccounts',
  'interest-coverage': 'annualAccounts',
  'pe-vs-history': 'annualAccounts',
  'fcf-years': 'annualAccounts',
  'margin-trend': 'annualAccounts',
  'net-debt-ebitda': 'annualAccounts',
  dilution: 'annualAccounts',
  payout: 'annualAccounts',
  'report-age': 'annualAccounts',
  'max-drawdown': 'risk',
  volatility: 'risk',
  'rise-12m': 'chart',
  'fall-12m': 'chart',
  'price-age': 'quote'
};

const ORDER_SENTENCE = {
  'market-closed': 'closed',
  'market-break': 'break',
  'session-edge': 'edge',
  'hours-unavailable': 'unavailable',
  'core-satellite': 'coreSatellite'
} as const;

/**
 * "Comprobaciones": plain-language checks of a stock in five questions, each with its figure, its threshold and why it matters. They count how many are fine, warnings or alerts and
 * never add up to a verdict. The sentences are written here from the facts the API gives; a missing figure says so with the reason and is never shown as fine.
 */
export function ChecksBlock({
  instrumentKey,
  blocks,
  reference
}: {
  instrumentKey: string;
  blocks: PageBlock[];
  /** What Claude is asked to analyse (the ISIN, the ticker or the key): the checklist's "ask Claude" line. */
  reference?: string;
}) {
  const t = useT();
  const c = t.market.checks;
  const query = useInstrumentChecks(instrumentKey, true);
  // The family's latest saved analysis answers the questions of the checklist that only reading can answer (the page's own analysis block asks for the same).
  const analysis = useInstrumentAnalysis(instrumentKey, null).data?.analysis ?? null;
  const [showAll, setShowAll] = useState(false);
  const data = query.data;

  const regions = t.market.admin.regions as Record<string, string>;
  const rules = t.market.admin.funnel.rules;
  const rule = (name: string) => rules[name] ?? name;
  const nameOf = (key: string) => (c.lines as Record<string, { name: string }>)[key]?.name ?? key;
  const facts = (line: CheckLine): CheckFacts => {
    const built = buildFacts(line);
    if (built.s.region) built.s = { ...built.s, region: regions[built.s.region] ?? built.s.region };
    return built;
  };

  if (query.isLoading) return <Skeleton className="h-48 w-full" />;
  if (query.error || !data) {
    return (
      <BlockCard title={c.title} info={c.info} empty={c.failed}>
        <ErrorNotice error={query.error} />
      </BlockCard>
    );
  }

  const total = data.summary.total;
  const sourceText = [
    data.computedAt ? c.computed(formatDateTime(data.computedAt)) : null,
    data.paramsVersion ? c.version(data.paramsVersion) : null,
    data.funnelAsOf ? c.weeklyRun(data.funnelAsOf.slice(0, 10).split('-').reverse().join('/')) : null
  ]
    .filter(Boolean)
    .join(' · ');

  const hidden = tally(data.checks);

  const text = (line: CheckLine, f: CheckFacts) => {
    if (line.level === 'NoData') return c.reason(line.reason, rule);
    if (line.level === 'NotApplicable') return c.notApplicable(line.reason);
    return (c.lines as Record<string, { sentence: (f: CheckFacts) => string }>)[line.key]?.sentence(f) ?? '';
  };

  return (
    <BlockCard title={c.title} info={c.info} sourceText={sourceText}>
      <p className="text-base font-medium" data-testid="checks-summary">
        {c.summary(total.alerts, total.warnings, total.ok, total.noData)}
      </p>
      <Tabs defaultValue="questions">
        <TabsList aria-label={c.checklist.tabsLabel}>
          <TabsTrigger value="questions">{c.checklist.byQuestion}</TabsTrigger>
          <TabsTrigger value="checklist">{c.checklist.tab}</TabsTrigger>
        </TabsList>
        <TabsContent value="questions">
          {sum(hidden) > 0 && (
            <Button
              type="button"
              variant="link"
              size="sm"
              className="h-auto p-0"
              aria-expanded={showAll}
              onClick={() => setShowAll((value) => !value)}
            >
              {showAll ? c.hideCollapsed : c.showCollapsed(hidden.ok, hidden.noData, hidden.notApplicable)}
            </Button>
          )}

          {data.checks.length === 0 ? (
            <p className="text-sm text-muted-foreground">{c.none}</p>
          ) : (
            QUESTIONS.map((question) => {
              const lines = data.checks
                .filter((line) => line.question === question)
                .sort((a, b) => SEVERITY.indexOf(a.level) - SEVERITY.indexOf(b.level));
              if (lines.length === 0) return null;
              const shown = showAll ? lines : lines.filter((line) => !COLLAPSIBLE.includes(line.level));
              const inQuestion = showAll
                ? { ok: 0, noData: 0, notApplicable: 0 }
                : tally(lines.filter((line) => COLLAPSIBLE.includes(line.level)));
              return (
                <section key={question} aria-labelledby={`checks-${question}`} className="space-y-2">
                  <h3 id={`checks-${question}`} className="text-sm font-semibold">
                    {c.questions[question]}
                  </h3>
                  <ul className="space-y-2">
                    {shown.map((line) => {
                      const f = facts(line);
                      const entry = (c.lines as Record<string, { name: string; why: string }>)[line.key];
                      const target = SOURCE_BLOCK[line.key];
                      const origin = line.key === 'origin';
                      return (
                        <li key={line.key} className="flex gap-2 text-sm" data-check={line.key} data-level={line.level}>
                          <CheckLevelMark level={line.level} />
                          <div className="min-w-0 flex-1 space-y-1">
                            {origin ? (
                              <>
                                <p className="font-medium">{c.origin.title}</p>
                                <ul className="list-disc space-y-0.5 pl-5">
                                  {line.notes.map((note) => (
                                    <li key={note}>{c.origin.note(note, nameOf)}</li>
                                  ))}
                                </ul>
                              </>
                            ) : (
                              <>
                                <p>{text(line, f)}</p>
                                {line.notes.includes('reference-not-set') && (
                                  <p className="text-xs text-muted-foreground">{c.reference.notSet}</p>
                                )}
                              </>
                            )}
                            <div className="flex flex-wrap items-center gap-x-4 gap-y-1">
                              {entry && line.level !== 'NotApplicable' && (
                                <details className="text-xs text-muted-foreground">
                                  <summary className="cursor-pointer select-none hover:text-foreground">
                                    {c.whyShow}
                                  </summary>
                                  <p className="mt-1 max-w-prose">{entry.why}</p>
                                </details>
                              )}
                              {target && blocks.includes(target) && line.level !== 'NotApplicable' && (
                                <a
                                  href={`#block-${target}`}
                                  className="inline-flex items-center gap-1 text-xs text-muted-foreground hover:text-foreground"
                                >
                                  <Link2 className="size-3" aria-hidden="true" />
                                  {c.seeFigure}
                                </a>
                              )}
                            </div>
                          </div>
                        </li>
                      );
                    })}
                  </ul>
                  {sum(inQuestion) > 0 && (
                    <p className="text-xs text-muted-foreground">
                      {c.collapsedInQuestion(inQuestion.ok, inQuestion.noData, inQuestion.notApplicable)}
                    </p>
                  )}
                </section>
              );
            })
          )}

          {data.beforeOrder.length > 0 && (
            <section aria-labelledby="checks-order" className="space-y-2 border-t pt-4">
              <h3 id="checks-order" className="text-sm font-semibold">
                {c.order.title}
              </h3>
              <ul className="space-y-2">
                {data.beforeOrder.map((line) => {
                  const sentence = ORDER_SENTENCE[line.key as keyof typeof ORDER_SENTENCE];
                  return (
                    <li key={line.key} className="flex gap-2 text-sm" data-order={line.key} data-level={line.level}>
                      <CheckLevelMark level={line.level} />
                      <p>{sentence ? c.order[sentence](buildOrderFacts(line)) : line.key}</p>
                    </li>
                  );
                })}
              </ul>
            </section>
          )}
        </TabsContent>
        <TabsContent value="checklist">
          <ChecklistView
            data={data}
            reference={reference ?? instrumentKey}
            lineText={(line) => text(line, facts(line))}
            claude={claudeItemsOf(analysis?.sections)}
            claudeFrom={analysis ? { date: formatDay(analysis.createdAt), outOfDate: analysis.outOfDate } : undefined}
          />
        </TabsContent>
      </Tabs>

      <div className="space-y-0.5 border-t pt-3 text-xs text-muted-foreground">
        {data.reference && (
          <p>
            {c.reference.set(
              formatRatio(data.reference.rate, 2),
              data.reference.label,
              data.reference.asOf.split('-').reverse().join('/')
            )}
          </p>
        )}
        {c.fixedNotes.map((note) => (
          <p key={note}>{note}</p>
        ))}
      </div>
    </BlockCard>
  );
}
