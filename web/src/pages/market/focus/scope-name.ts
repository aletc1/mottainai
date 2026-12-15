import type { FocusScope } from '@/lib/focus-scope';
import type { useT } from '@/lib/i18n/use-t';

/** The name of a scope in the interface language: `Europe · Health care`. */
export function scopeName(scope: FocusScope, t: ReturnType<typeof useT>): string {
  const f = t.market.focus;
  const sectors = t.market.sectors as Record<string, string>;
  const industries = t.market.industries as Record<string, string>;
  const parts = [
    scope.region ? (f.regions[scope.region] ?? scope.region) : null,
    scope.sector ? (sectors[scope.sector] ?? scope.sector) : null,
    scope.industry ? (industries[scope.industry] ?? scope.industry) : null,
    scope.index ?? null
  ].filter((part): part is string => part !== null);
  return parts.length === 0 ? f.scope.global : f.scope.name(parts);
}
