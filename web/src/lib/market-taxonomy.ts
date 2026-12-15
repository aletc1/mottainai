/**
 * The sector of each industry and the order of the sectors, written out here because the web build cannot reach the server's `taxonomy.json` (the Docker image copies only `web/`).
 * `market-taxonomy.test.ts` compares this with the server's file, so a new industry fails the build until it is added.
 */
export const SECTORS = [
  'energy',
  'materials',
  'industrials',
  'consumer_discretionary',
  'consumer_staples',
  'health',
  'financials',
  'technology',
  'communication',
  'utilities',
  'real_estate'
] as const;

export const SECTOR_OF_INDUSTRY: Readonly<Record<string, string>> = {
  oil_gas_integrated: 'energy',
  oil_gas_upstream: 'energy',
  oil_gas_midstream: 'energy',
  oil_gas_services: 'energy',
  oil_gas_refining: 'energy',
  chemicals: 'materials',
  construction_materials: 'materials',
  metals_mining: 'materials',
  steel: 'materials',
  paper_forest: 'materials',
  packaging: 'materials',
  aerospace_defense: 'industrials',
  building_products: 'industrials',
  construction_engineering: 'industrials',
  electrical_equipment: 'industrials',
  machinery: 'industrials',
  conglomerates: 'industrials',
  trading_distribution: 'industrials',
  commercial_services: 'industrials',
  airlines: 'industrials',
  transport_shipping: 'industrials',
  logistics_infrastructure: 'industrials',
  automobiles: 'consumer_discretionary',
  auto_parts: 'consumer_discretionary',
  household_durables: 'consumer_discretionary',
  leisure_products: 'consumer_discretionary',
  apparel_luxury: 'consumer_discretionary',
  hotels_restaurants_leisure: 'consumer_discretionary',
  retail_specialty: 'consumer_discretionary',
  retail_internet: 'consumer_discretionary',
  food_products: 'consumer_staples',
  beverages: 'consumer_staples',
  tobacco: 'consumer_staples',
  household_personal_products: 'consumer_staples',
  food_staples_retail: 'consumer_staples',
  pharmaceuticals: 'health',
  biotechnology: 'health',
  medtech: 'health',
  health_services: 'health',
  life_science_tools: 'health',
  health_distribution: 'health',
  banks: 'financials',
  insurance: 'financials',
  capital_markets: 'financials',
  diversified_financials: 'financials',
  consumer_finance: 'financials',
  software: 'technology',
  it_services: 'technology',
  semiconductors: 'technology',
  semiconductor_equipment: 'technology',
  hardware_equipment: 'technology',
  electronic_components: 'technology',
  telecom: 'communication',
  media_entertainment: 'communication',
  advertising: 'communication',
  interactive_media: 'communication',
  electric_utilities: 'utilities',
  gas_utilities: 'utilities',
  water_utilities: 'utilities',
  multi_utilities: 'utilities',
  independent_power_renewables: 'utilities',
  reits: 'real_estate',
  real_estate_management: 'real_estate'
};

/** The industries of a sector, in the taxonomy's order. */
export function industriesOf(sector: string): string[] {
  return Object.entries(SECTOR_OF_INDUSTRY)
    .filter(([, owner]) => owner === sector)
    .map(([industry]) => industry);
}
