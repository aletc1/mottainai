/** The four parts of the spending split ("fixed, essential, discretionary" and what has no nature), as the API's `nature` parameter takes them. */
export const natureKeys = ['fixed', 'essential', 'discretionary', 'unassigned'] as const;

export type NatureKey = (typeof natureKeys)[number];

/** A value from the address, or `''` when it is not one of the four: nothing else ever reaches the API from here. */
export function parseNature(value: string | null | undefined): NatureKey | '' {
  return natureKeys.find((key) => key === value) ?? '';
}
