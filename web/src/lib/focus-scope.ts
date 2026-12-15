import { SECTOR_OF_INDUSTRY, SECTORS } from '@/lib/market-taxonomy';

/** The regions the funnel knows, as the server names them (case matters: `region:europe` is refused). */
export const REGIONS = ['US', 'Europe', 'Japan', 'AsiaPacific', 'Canada', 'Other'] as const;
export type Region = (typeof REGIONS)[number];

/**
 * A slice of the global rank. Mirrors the server's `FocusScope.TryParse` so a hand-edited address never reaches a request: a region, a sector or an industry (not both), or an index on its own.
 * An empty scope is the global list.
 */
export interface FocusScope {
  region?: Region;
  sector?: string;
  industry?: string;
  index?: string;
}

const INDEX_KEY = /^[a-z0-9][a-z0-9-]{0,39}$/;

export function isRegion(value: string | null | undefined): value is Region {
  return value !== null && value !== undefined && (REGIONS as readonly string[]).includes(value);
}

export function isSector(value: string | undefined): boolean {
  return value !== undefined && (SECTORS as readonly string[]).includes(value);
}

export function isIndustry(value: string | undefined): boolean {
  return value !== undefined && Object.hasOwn(SECTOR_OF_INDUSTRY, value);
}

/** The scope written in an address (`region:US,sector:health`), or null when it is not one the server would accept. Null and `global` are the global list. */
export function parseScope(text: string | null | undefined): FocusScope | null {
  if (text === null || text === undefined || text === 'global') return {};
  if (text === '') return null;
  if (text.length > 80) return null;
  const scope: FocusScope = {};
  for (const part of text.split(',')) {
    const pair = part.split(':');
    if (pair.length !== 2) return null;
    const [name, value] = pair;
    if (name === 'region' && scope.region === undefined && isRegion(value)) scope.region = value;
    else if (name === 'sector' && scope.sector === undefined && isSector(value)) scope.sector = value;
    else if (name === 'industry' && scope.industry === undefined && isIndustry(value)) scope.industry = value;
    else if (name === 'index' && scope.index === undefined && INDEX_KEY.test(value)) scope.index = value;
    else return null;
  }
  const others = scope.region !== undefined || scope.sector !== undefined || scope.industry !== undefined;
  if ((scope.index !== undefined && others) || (scope.sector !== undefined && scope.industry !== undefined))
    return null;
  return scope;
}

/** The canonical text of a scope (region, sector, industry, index), the one the server answers with. */
export function formatScope(scope: FocusScope): string {
  const parts = [
    scope.region ? `region:${scope.region}` : null,
    scope.sector ? `sector:${scope.sector}` : null,
    scope.industry ? `industry:${scope.industry}` : null,
    scope.index ? `index:${scope.index}` : null
  ].filter((part): part is string => part !== null);
  return parts.length === 0 ? 'global' : parts.join(',');
}

export function isGlobalScope(scope: FocusScope): boolean {
  return formatScope(scope) === 'global';
}

/** Whether the standing to show is the region's (a plain regional list) or the global one (everywhere else), as the MCP answer does. */
export function usesRegionStanding(scope: FocusScope): boolean {
  return (
    scope.region !== undefined &&
    scope.sector === undefined &&
    scope.industry === undefined &&
    scope.index === undefined
  );
}

export type ScopeField = 'region' | 'sector' | 'industry' | 'index';

/** The scope after a person changes one selector (an empty value clears it). A sector and an industry are never together (the industry already says its sector) and an index stands alone. */
export function changeScope(scope: FocusScope, field: ScopeField, value: string): FocusScope {
  const next: FocusScope = { ...scope };
  if (field === 'index') return value ? { index: value } : {};
  delete next.index;
  if (field === 'region') {
    if (isRegion(value)) next.region = value;
    else delete next.region;
  } else if (field === 'sector') {
    delete next.industry;
    if (value) next.sector = value;
    else delete next.sector;
  } else if (value) {
    delete next.sector;
    next.industry = value;
  } else if (next.industry) {
    // "All industries" under an industry goes back to its sector.
    next.sector = SECTOR_OF_INDUSTRY[next.industry];
    delete next.industry;
  }
  return next;
}

/** The sector the selectors show: the chosen one, or the one the chosen industry belongs to. */
export function shownSector(scope: FocusScope): string {
  return scope.sector ?? (scope.industry ? (SECTOR_OF_INDUSTRY[scope.industry] ?? '') : '');
}
