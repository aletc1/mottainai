import { describe, expect, it } from 'vitest';
import { buildColorMap, safeColor, seriesVar } from './colors';

describe('safeColor', () => {
  it('lets a hex colour through and nothing that could reach a style', () => {
    expect(safeColor('#8b5cf6')).toBe('#8b5cf6');
    expect(safeColor('red; background:url(x)')).toBeNull();
    expect(safeColor('#fff')).toBeNull();
    expect(safeColor(null)).toBeNull();
  });
});

describe('buildColorMap', () => {
  const node = (id: string, parentId: string | null, color: string | null = null) => ({ id, parentId, color });

  it('keeps the colour a node has and inherits nothing across siblings', () => {
    const colors = buildColorMap([node('a', null, '#8b5cf6'), node('b', null)]);
    expect(colors.get('a')).toBe('#8b5cf6');
    expect(colors.get('b')).toBe(seriesVar(0));
  });

  it('gives uncoloured siblings different slots, in a fixed order', () => {
    const nodes = [node('c', null), node('a', null), node('b', null)];
    const colors = buildColorMap(nodes);
    expect([colors.get('a'), colors.get('b'), colors.get('c')]).toEqual([seriesVar(0), seriesVar(1), seriesVar(2)]);
    // The same tree in another order paints the same.
    expect(buildColorMap([...nodes].reverse()).get('b')).toBe(colors.get('b'));
  });

  it('tells a parent from its stacked children', () => {
    const colors = buildColorMap([node('p', null), node('x', 'p'), node('y', 'p')]);
    expect(colors.get('p')).toBe(seriesVar(0));
    expect(colors.get('x')).not.toBe(colors.get('p'));
    expect(colors.get('x')).not.toBe(colors.get('y'));
  });

  it('wraps after eight slots', () => {
    expect(seriesVar(8)).toBe(seriesVar(0));
  });
});
