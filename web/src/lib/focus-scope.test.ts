import { describe, expect, it } from 'vitest';
import {
  changeScope,
  formatScope,
  isGlobalScope,
  parseScope,
  shownSector,
  usesRegionStanding
} from '@/lib/focus-scope';

describe('parseScope', () => {
  it('reads every scope the server accepts and writes it back in the server’s order', () => {
    for (const [text, canonical] of [
      ['global', 'global'],
      ['region:Europe', 'region:Europe'],
      ['sector:technology', 'sector:technology'],
      ['industry:software', 'industry:software'],
      ['region:US,sector:health', 'region:US,sector:health'],
      ['sector:health,region:US', 'region:US,sector:health'],
      ['region:Japan,industry:software', 'region:Japan,industry:software'],
      ['index:ibex35', 'index:ibex35']
    ] as const) {
      const scope = parseScope(text);
      expect(scope, text).not.toBeNull();
      expect(formatScope(scope!)).toBe(canonical);
    }
  });

  it('takes an absent scope as the global list', () => {
    expect(parseScope(null)).toEqual({});
    expect(isGlobalScope(parseScope(undefined)!)).toBe(true);
  });

  it('refuses what the server refuses, so a hand-edited address never reaches a request', () => {
    for (const bad of [
      '',
      'region:europe',
      'region:Mars',
      'sector:nonsense',
      'industry:nonsense',
      'sector:health,industry:software',
      'index:ibex35,region:US',
      'index:../x',
      'region:US,region:Europe',
      'region',
      'region:US:Europe',
      'global;drop',
      'a'.repeat(100)
    ]) {
      expect(parseScope(bad), bad).toBeNull();
    }
  });
});

describe('changeScope', () => {
  it('keeps a region while the sector changes, and never keeps a sector with an industry', () => {
    let scope = changeScope({}, 'region', 'Europe');
    scope = changeScope(scope, 'sector', 'health');
    expect(formatScope(scope)).toBe('region:Europe,sector:health');
    scope = changeScope(scope, 'industry', 'software');
    expect(formatScope(scope)).toBe('region:Europe,industry:software');
    expect(shownSector(scope)).toBe('technology');
    // "All industries" under an industry goes back to its sector.
    expect(formatScope(changeScope(scope, 'industry', ''))).toBe('region:Europe,sector:technology');
    expect(formatScope(changeScope(scope, 'sector', 'energy'))).toBe('region:Europe,sector:energy');
  });

  it('lets an index stand alone and clears it when something else is chosen', () => {
    const index = changeScope({ region: 'US', sector: 'health' }, 'index', 'ibex35');
    expect(formatScope(index)).toBe('index:ibex35');
    expect(formatScope(changeScope(index, 'region', 'US'))).toBe('region:US');
    expect(formatScope(changeScope(index, 'index', ''))).toBe('global');
  });

  it('clears a region with an empty value', () => {
    expect(formatScope(changeScope({ region: 'US' }, 'region', ''))).toBe('global');
  });
});

describe('usesRegionStanding', () => {
  it('is true only for a plain regional list', () => {
    expect(usesRegionStanding({ region: 'US' })).toBe(true);
    expect(usesRegionStanding({ region: 'US', sector: 'health' })).toBe(false);
    expect(usesRegionStanding({})).toBe(false);
    expect(usesRegionStanding({ index: 'ibex35' })).toBe(false);
  });
});
