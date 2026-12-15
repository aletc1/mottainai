import type { FocusMovement, FunnelQuotedParameters } from '@/hooks/data/market-focus';
import type { Messages } from '@/lib/i18n/messages';
import { quotedText, type QuotedText } from '@/pages/market/focus/quoted-text';

type Entry = string | ((q: QuotedText) => string);

function resolve(table: Record<string, Entry>, code: string | null | undefined, q: QuotedText): string | null {
  if (!code || !Object.hasOwn(table, code)) return null;
  const entry = table[code];
  return typeof entry === 'function' ? entry(q) : entry;
}

/** What a rule that stops a company asks for (a condition it fails), in plain words with the run's own numbers. */
export function ruleCondition(rule: string | null | undefined, q: QuotedText, t: Messages): string | null {
  return resolve(t.market.focus.reasons.conditions, rule, q);
}

/** What is missing when a company stops for want of data. */
export function missingWhat(rule: string | null | undefined, q: QuotedText, t: Messages): string | null {
  return resolve(t.market.focus.reasons.missing, rule, q);
}

export function stageName(stage: number | null | undefined, t: Messages): string {
  const names = t.market.focus.stages;
  return stage === null || stage === undefined ? '' : (names[stage] ?? '');
}

/** Why a company stopped, as the asset page says it: "it does not meet: …" or "missing data: …". */
export function stoppedSentence(
  reason: 'Data' | 'Filter' | null | undefined,
  rule: string | null | undefined,
  q: QuotedText,
  t: Messages
): string {
  const r = t.market.focus.reasons;
  if (reason === 'Filter') {
    const condition = ruleCondition(rule, q, t);
    return condition ? r.failsFilterNow(condition) : r.unknown;
  }
  if (reason === 'Data') {
    const what = missingWhat(rule, q, t);
    return what ? r.missingData(what) : r.unknown;
  }
  return r.unknown;
}

/** The reason of a movement in plain words. A `Params` detail is `reason:detail` (or only `reason`): the original reason is told inside the sentence about the parameters. */
export function movementReason(
  reason: FocusMovement['reason'],
  detail: string | null,
  q: QuotedText,
  t: Messages
): string {
  const r = t.market.focus.reasons;
  switch (reason) {
    case 'Score':
      if (detail === 'sector-cap') return r.sectorCap(q);
      if (detail === 'left-scope') return r.leftScope;
      return r.score;
    case 'Filter': {
      const condition = ruleCondition(detail, q, t);
      return condition ? r.failsFilter(condition) : r.unknown;
    }
    case 'Data': {
      if (detail === 'not-evaluated') return r.notEvaluated;
      const what = missingWhat(detail, q, t);
      return what ? r.missingData(what) : r.unknown;
    }
    case 'Params': {
      if (!detail) return r.params;
      const split = detail.indexOf(':');
      const original = (split < 0 ? detail : detail.slice(0, split)).toLowerCase();
      const rest = split < 0 ? null : detail.slice(split + 1);
      const mapped =
        original === 'score' ? 'Score' : original === 'filter' ? 'Filter' : original === 'data' ? 'Data' : null;
      return mapped ? r.paramsAnd(movementReason(mapped, rest, q, t)) : r.params;
    }
    default:
      return r.unknown;
  }
}

export function movementSentence(m: FocusMovement, p: FunnelQuotedParameters, t: Messages): string {
  return movementReason(m.reason, m.detail, quotedText(p), t);
}
