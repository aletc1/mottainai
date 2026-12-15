import { CircleCheck, CircleHelp, CircleX, Info, type LucideIcon } from 'lucide-react';
import { CopyField } from '@/components/copy-field';
import type { CheckLine, InstrumentChecks, ScreenOutcome } from '@/hooks/data/market';
import { formatDateTime } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { PlainMarkdown } from '@/lib/plain-markdown';
import { buildFacts, buildScreenFacts } from '@/pages/market/checks/check-facts';
import { CheckLevelMark } from '@/pages/market/checks/check-level';
import type { ClaudeItem, ItemId } from '@/pages/market/checks/claude-items';

/** The thirteen questions of the method, each with the checks that answer it. A question the numbers cannot answer has none, and says who does: the person, Claude, or both. */
const ITEMS: { id: ItemId; checks: string[]; person?: boolean; claude?: boolean }[] = [
  { id: 'business-model', checks: [], person: true, claude: true },
  { id: 'revenue', checks: ['revenue-cagr', 'sales-vs-profit'] },
  { id: 'eps', checks: ['eps-cagr'] },
  { id: 'fcf', checks: ['fcf-years', 'fcf-per-share-cagr'] },
  { id: 'roic', checks: ['roic', 'roic-years'] },
  { id: 'debt', checks: ['net-debt-ebitda', 'interest-coverage'] },
  { id: 'margins', checks: ['margin-trend', 'net-margin'] },
  { id: 'moat', checks: [], claude: true },
  { id: 'runway', checks: [], claude: true },
  { id: 'capital', checks: ['dilution', 'payout'], claude: true },
  { id: 'valuation', checks: ['price-vs-range', 'implied-return', 'pe-vs-history', 'pe-band'] },
  { id: 'risks', checks: ['max-drawdown', 'volatility', 'fall-12m'], claude: true },
  { id: 'ten-years', checks: [], person: true }
];

/** The mark of a criterion of the screen: an icon and its word for a screen reader. Met uses the "fine" icon; a criterion not met is neutral grey, because it is not an alert. */
const SCREEN_MARKS: Record<ScreenOutcome, { icon: LucideIcon; className: string }> = {
  Met: { icon: CircleCheck, className: 'text-emerald-700 dark:text-emerald-400' },
  NotMet: { icon: CircleX, className: 'text-muted-foreground' },
  NoData: { icon: CircleHelp, className: 'text-muted-foreground' },
  NotApplicable: { icon: Info, className: 'text-muted-foreground' }
};

function ScreenMark({ outcome }: { outcome: ScreenOutcome }) {
  const labels = useT().market.checks.checklist.screen.outcomes;
  const { icon: Icon, className } = SCREEN_MARKS[outcome];
  return (
    <span className={`mt-0.5 shrink-0 ${className}`}>
      <Icon className="size-4" aria-hidden="true" />
      <span className="sr-only">{labels[outcome]}</span>
    </span>
  );
}

/**
 * The long-term checklist (INV-7b): five key indicators, the initial screen of nine criteria and thirteen questions, each tied to the checks that answer it. It counts and never grades: a question has no mark of its own, a criterion that is not
 * met is not an alert, and a missing figure is never counted as met. The questions only a person can answer say so and store nothing.
 */
export function ChecklistView({
  data,
  reference,
  lineText,
  claude,
  claudeFrom
}: {
  data: InstrumentChecks;
  /** What Claude is asked to analyse: the ISIN, the ticker or the key. */
  reference: string;
  /** The sentence of a check line, as the "by question" view writes it. */
  lineText: (line: CheckLine) => string;
  claude?: Partial<Record<ItemId, ClaudeItem>>;
  /** The analysis the Claude parts come from: its date, and whether it is old. */
  claudeFrom?: { date: string; outOfDate: boolean };
}) {
  const t = useT();
  const c = t.market.checks;
  const k = c.checklist;
  const rules = t.market.admin.funnel.rules;
  const rule = (name: string) => rules[name] ?? name;
  const byKey = new Map(data.checks.map((line) => [line.key, line]));
  const nameOf = (key: string) => (c.lines as Record<string, { name: string }>)[key]?.name ?? key;
  const instruction = t.market.analysis.instruction(data.name, reference);
  const anyClaude = Object.values(claude ?? {}).some(Boolean);

  const figureOf = (check: string): { value: string; line: CheckLine | undefined } => {
    const line = byKey.get(check);
    if (!line || line.level === 'NoData') return { value: k.key.noData, line };
    if (line.level === 'NotApplicable') return { value: k.key.notApplicable, line };
    const f = buildFacts(line);
    switch (check) {
      case 'roic':
        return { value: f.pct(f.n.value) + (f.s.taxBasis === 'notional' ? ` · ${k.key.taxAssumed}` : ''), line };
      case 'eps-cagr':
      case 'fcf-per-share-cagr':
        return { value: f.n.rate === undefined ? k.key.notPositive : k.key.perYear(f.signed(f.n.rate)), line };
      case 'net-debt-ebitda':
        return {
          value:
            f.reason === 'net-cash'
              ? k.key.netCash
              : f.reason === 'ebitda-not-positive'
                ? k.key.ebitdaNotPositive
                : `${f.num(f.n.ratio)}×`,
          line
        };
      default:
        return { value: '', line };
    }
  };

  const price = () => {
    const pe = byKey.get('pe-band');
    const pfcf = byKey.get('p-fcf');
    const parts = [
      pe && pe.level !== 'NoData' && pe.level !== 'NotApplicable' ? k.key.pe(buildFacts(pe).num(pe.figures.pe)) : null,
      pfcf && pfcf.level !== 'NoData' && pfcf.level !== 'NotApplicable'
        ? k.key.pFcf(buildFacts(pfcf).num(pfcf.figures.ratio))
        : null
    ].filter(Boolean);
    return { value: parts.length > 0 ? parts.join(' · ') : k.key.noData, line: pe };
  };

  const indicators = [
    { id: 'roic' as const, ...figureOf('roic') },
    { id: 'eps' as const, ...figureOf('eps-cagr') },
    { id: 'fcf' as const, ...figureOf('fcf-per-share-cagr') },
    { id: 'debt' as const, ...figureOf('net-debt-ebitda') },
    { id: 'price' as const, ...price() }
  ];

  const screen = data.screen;
  const screenText = (line: NonNullable<typeof screen>['lines'][number]) => {
    if (line.outcome === 'NoData') return c.reason(line.reason, rule);
    if (line.outcome === 'NotApplicable') return c.notApplicable(line.reason);
    const entry = (
      k.screen.criteria as Record<string, { sentence: (f: ReturnType<typeof buildScreenFacts>) => string }>
    )[line.key];
    return entry?.sentence(buildScreenFacts(line)) ?? '';
  };

  return (
    <div className="space-y-6" data-testid="checklist">
      <p className="text-sm text-muted-foreground">{k.intro}</p>

      <section aria-labelledby="checklist-key" className="space-y-2">
        <h3 id="checklist-key" className="text-sm font-semibold">
          {k.key.title}
        </h3>
        <ul className="grid gap-2 sm:grid-cols-2">
          {indicators.map(({ id, value, line }) => (
            <li key={id} className="flex items-start gap-2 rounded-lg border px-3 py-2 text-sm" data-indicator={id}>
              <CheckLevelMark level={line?.level ?? 'NoData'} />
              <div className="min-w-0">
                <p className="text-xs text-muted-foreground">{k.key.names[id]}</p>
                <p className="font-medium tabular-nums">{value}</p>
              </div>
            </li>
          ))}
        </ul>
      </section>

      <section aria-labelledby="checklist-screen" className="space-y-2" data-testid="checklist-screen">
        <h3 id="checklist-screen" className="text-sm font-semibold">
          {k.screen.title}
        </h3>
        <p className="text-xs text-muted-foreground">{k.screen.intro}</p>
        {screen ? (
          <>
            <p className="text-base font-medium" data-testid="screen-summary">
              {k.screen.summary(screen.counts)}
            </p>
            <ul className="space-y-2">
              {screen.lines.map((line) => (
                <li key={line.key} className="flex gap-2 text-sm" data-screen={line.key} data-outcome={line.outcome}>
                  <ScreenMark outcome={line.outcome} />
                  <div className="min-w-0 flex-1">
                    <p className="text-xs text-muted-foreground">
                      {(k.screen.criteria as Record<string, { name: string }>)[line.key]?.name ?? line.key}
                    </p>
                    <p>{screenText(line)}</p>
                  </div>
                </li>
              ))}
            </ul>
            <p className="text-xs text-muted-foreground">{k.screen.computed(formatDateTime(screen.computedAt))}</p>
          </>
        ) : (
          <p className="text-sm text-muted-foreground">{k.screen.none}</p>
        )}
      </section>

      <section aria-labelledby="checklist-items" className="space-y-2">
        <h3 id="checklist-items" className="text-sm font-semibold">
          {k.items.title}
        </h3>
        <p className="text-xs text-muted-foreground">{k.items.intro}</p>
        {anyClaude && claudeFrom && (
          <p className="text-xs text-muted-foreground">
            {k.items.claudeFrom(claudeFrom.date)} {claudeFrom.outOfDate ? k.items.claudeOld : ''}
          </p>
        )}
        <ol className="space-y-2">
          {ITEMS.map((item, index) => {
            const lines = item.checks
              .map((key) => byKey.get(key))
              .filter((line): line is CheckLine => line !== undefined);
            const entry = (k.items.list as Record<string, { title: string; hint?: string }>)[item.id];
            const said = claude?.[item.id];
            return (
              <li key={item.id} data-item={item.id}>
                <details className="rounded-lg border px-3 py-2">
                  <summary className="flex cursor-pointer flex-wrap items-center gap-x-3 gap-y-1 text-sm select-none">
                    <span className="font-medium">
                      {index + 1}. {entry.title}
                    </span>
                    {lines.length > 0 && (
                      <span className="flex gap-1" role="group" aria-label={k.items.marks}>
                        {lines.map((line) => (
                          <CheckLevelMark key={line.key} level={line.level} />
                        ))}
                      </span>
                    )}
                  </summary>
                  <div className="mt-3 space-y-3 text-sm">
                    {item.person && (
                      <div className="space-y-1">
                        <p>{k.items.forYou}</p>
                        {entry.hint && <p className="text-xs text-muted-foreground">{entry.hint}</p>}
                      </div>
                    )}
                    {lines.length > 0 && (
                      <ul className="space-y-2">
                        {lines.map((line) => (
                          <li key={line.key} className="flex gap-2" data-check={line.key} data-level={line.level}>
                            <CheckLevelMark level={line.level} />
                            <div className="min-w-0">
                              <p className="text-xs text-muted-foreground">{nameOf(line.key)}</p>
                              <p>{lineText(line)}</p>
                            </div>
                          </li>
                        ))}
                      </ul>
                    )}
                    {item.claude && (
                      <div className="space-y-1 rounded-lg bg-muted/50 px-3 py-2">
                        <p className="text-xs font-medium">{k.items.claudePart}</p>
                        {said?.mark || said?.text ? (
                          <>
                            {said.mark && <p>{k.items.claudeMarks[said.mark]}</p>}
                            {said.text && <PlainMarkdown text={said.text} />}
                          </>
                        ) : (
                          <p className="text-muted-foreground">{k.items.notAnalysed}</p>
                        )}
                      </div>
                    )}
                  </div>
                </details>
              </li>
            );
          })}
        </ol>
        {!anyClaude && (
          <div className="space-y-2 pt-2">
            <p className="text-sm">{k.items.askClaude}</p>
            <CopyField
              label={t.market.analysis.instructionLabel}
              value={instruction}
              copyLabel={t.market.analysis.copy}
              copiedLabel={t.market.analysis.copied}
            />
          </div>
        )}
      </section>

      <div className="space-y-0.5 border-t pt-3 text-xs text-muted-foreground">
        {k.notes.map((note) => (
          <p key={note}>{note}</p>
        ))}
      </div>
    </div>
  );
}
