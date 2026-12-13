/**
 * Colours of the dashboard. A category or tag keeps the colour the family gave it in every view; the ones without
 * get a slot of the validated categorical palette (index.css, `--series-1..8`, stepped separately for light and dark),
 * taken in a fixed order among their siblings so a filter never repaints a survivor. Colour is never the only cue:
 * every mark also has a name next to it.
 */
const HEX = /^#[0-9a-fA-F]{6}$/;

export const seriesVar = (slot: number) => `var(--series-${(((slot % 8) + 8) % 8) + 1})`;

/** Income against spending, the two lines of the cash-flow chart: the first two slots, which stay apart for every kind of colour vision. */
export const INCOME_COLOR = seriesVar(0);
export const SPENDING_COLOR = seriesVar(1);
export const NEUTRAL_COLOR = 'var(--muted-foreground)';

/** A negative net, in the theme's red (its own value for light and dark). The sign and the side of the zero line say it too; red is never the only cue. */
export const NEGATIVE_COLOR = 'var(--destructive)';

/** How avoidable the spending is, or whether it follows income (variable): four slots of the validated palette and grey for what has no nature. */
export const NATURE_COLORS = {
  Fixed: seriesVar(0),
  Essential: seriesVar(2),
  Discretionary: seriesVar(1),
  Variable: seriesVar(3),
  Unassigned: NEUTRAL_COLOR
} as const;

export interface ColorNode {
  id: string;
  parentId: string | null;
  color: string | null;
}

/** Whether a colour from the API is safe to put in a style: `#rrggbb` and nothing else. */
export function safeColor(value: string | null | undefined): string | null {
  return value && HEX.test(value) ? value : null;
}

/**
 * One colour per node. Its own when it has one; otherwise the next fallback slot among its uncoloured siblings (ordered by id, so it does not move),
 * skipping the slot its parent wears so a parent and its stacked children are told apart.
 */
export function buildColorMap(nodes: ColorNode[]): Map<string, string> {
  const children = new Map<string | null, ColorNode[]>();
  for (const node of nodes) {
    const list = children.get(node.parentId) ?? [];
    list.push(node);
    children.set(node.parentId, list);
  }

  const colors = new Map<string, string>();
  const visit = (parentId: string | null, parentColor: string | null) => {
    const siblings = [...(children.get(parentId) ?? [])].sort((a, b) => a.id.localeCompare(b.id));
    let slot = 0;
    for (const node of siblings) {
      let color = safeColor(node.color);
      if (!color) {
        color = seriesVar(slot++);
        if (color === parentColor) color = seriesVar(slot++);
      }
      colors.set(node.id, color);
      visit(node.id, color);
    }
  };
  visit(null, null);
  return colors;
}
