import { describe, expect, it } from 'vitest';
import { en } from '@/lib/i18n/messages/en';
import { es } from '@/lib/i18n/messages/es';
import { cardSubtitle, taxonomyName } from '@/lib/market';
import { industriesOf, SECTOR_OF_INDUSTRY, SECTORS } from '@/lib/market-taxonomy';
import taxonomyText from '../../../src/Mottainai.Web/Application/Market/Classification/taxonomy.json?raw';

// The server's taxonomy is the source of truth: the dictionaries must name exactly its keys, in both languages.
const taxonomy = JSON.parse(taxonomyText) as {
  sectors: { code: string; en: string; es: string }[];
  industries: { code: string; sector: string; en: string; es: string }[];
};

describe('the sector and industry dictionaries', () => {
  it('have exactly the keys of the taxonomy, with its names', () => {
    for (const messages of [en, es]) {
      expect(Object.keys(messages.market.sectors).sort()).toEqual(taxonomy.sectors.map((s) => s.code).sort());
      expect(Object.keys(messages.market.industries).sort()).toEqual(taxonomy.industries.map((i) => i.code).sort());
    }
    for (const sector of taxonomy.sectors) {
      expect((en.market.sectors as Record<string, string>)[sector.code]).toBe(sector.en);
      expect((es.market.sectors as Record<string, string>)[sector.code]).toBe(sector.es);
    }
  });

  it('name a key, prefer the industry, and say nothing for an unknown key', () => {
    expect(taxonomyName('industrials', null, en)).toBe('Industrials');
    expect(taxonomyName('industrials', taxonomy.industries[0].code, en)).toBe(taxonomy.industries[0].en);
    expect(taxonomyName('industrials', 'constructor', en)).toBe('Industrials');
    expect(taxonomyName('toString', null, en)).toBeNull();
    expect(cardSubtitle({ assetClass: 'stock', subtitle: 'Alemania' }, en)).toBe('Alemania');
    expect(cardSubtitle({ assetClass: 'etp', subtitle: 'Fondo', sectorKey: 'energy' }, en)).toBe('Fondo');
  });
});

// The web build cannot import the server's file (the Docker image copies only web/), so the sector of each industry is written out in the app: this keeps it equal to the server's.
describe('the sector of each industry', () => {
  it('is the server’s, in the server’s order', () => {
    expect([...SECTORS]).toEqual(taxonomy.sectors.map((s) => s.code));
    expect(Object.fromEntries(taxonomy.industries.map((i) => [i.code, i.sector]))).toEqual(SECTOR_OF_INDUSTRY);
    for (const sector of taxonomy.sectors) {
      expect(industriesOf(sector.code)).toEqual(
        taxonomy.industries.filter((i) => i.sector === sector.code).map((i) => i.code)
      );
    }
  });
});
