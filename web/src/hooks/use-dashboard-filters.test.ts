import { describe, expect, it } from 'vitest';
import { apiFilters, movementsLink, parseHolder, transactionFilters } from './use-dashboard-filters';
import { parsePeriod } from '@/lib/period';

const id = '3f2b8c1e-5d4a-4b6f-9a7e-1c2d3e4f5a6b';
const march = parsePeriod('2026-03', '2026-03-15');

describe('parseHolder', () => {
  it('accepts everyone, joint and a member id; anything else is everyone', () => {
    expect(parseHolder(null)).toBe('');
    expect(parseHolder('joint')).toBe('joint');
    expect(parseHolder(id)).toBe(id);
    expect(parseHolder('me')).toBe('');
    expect(parseHolder('../../etc')).toBe('');
  });
});

describe('the filters that go to the API', () => {
  it('sends the period and a holder', () => {
    expect(apiFilters(march, '')).toBe('from=2026-03-01&to=2026-03-31');
    expect(apiFilters(march, 'joint')).toBe('from=2026-03-01&to=2026-03-31&holder=joint');
    expect(apiFilters(march, id)).toBe(`from=2026-03-01&to=2026-03-31&holder=${id}`);
  });

  it('asks the movement list for booked movements only, so it adds up to the figure', () => {
    expect(transactionFilters(march, '').get('status')).toBe('Booked');
    expect(transactionFilters(march, 'joint').get('joint')).toBe('true');
    expect(transactionFilters(march, id).get('holderId')).toBe(id);
  });

  it('links a figure to the movements behind it', () => {
    const link = movementsLink(march, '', { categoryId: id });
    expect(link.startsWith('/transactions?')).toBe(true);
    expect(new URLSearchParams(link.split('?')[1]).get('categoryId')).toBe(id);
  });
});
