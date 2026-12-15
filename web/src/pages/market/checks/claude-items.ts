import type { AnalysisMark, SavedAnalysis } from '@/hooks/data/market';

export type ItemId =
  | 'business-model'
  | 'revenue'
  | 'eps'
  | 'fcf'
  | 'roic'
  | 'debt'
  | 'margins'
  | 'moat'
  | 'runway'
  | 'capital'
  | 'valuation'
  | 'risks'
  | 'ten-years';

/** What Claude said about one of the questions only it can answer, read from the family's latest saved analysis: its mark and its text. */
export interface ClaudeItem {
  mark?: AnalysisMark;
  text?: string;
}

/** The text section of the analysis that answers each question only reading can answer. */
const SECTION_OF = {
  'business-model': 'businessModel',
  moat: 'moat',
  runway: 'growthRunway',
  capital: 'capitalAllocation',
  risks: 'risks'
} as const;

const MARKS: AnalysisMark[] = ['evidence', 'concern', 'unclear'];

/** What the family's latest saved analysis says to each question of the checklist: its text and its mark. An analysis saved before the checklist (schema version 1) says nothing to them. */
export function claudeItemsOf(sections: SavedAnalysis['sections'] | undefined): Partial<Record<ItemId, ClaudeItem>> {
  const items: Partial<Record<ItemId, ClaudeItem>> = {};
  for (const [item, section] of Object.entries(SECTION_OF) as [keyof typeof SECTION_OF, string][]) {
    const text = sections?.[section as keyof typeof sections];
    const raw = sections?.[`${section}Mark` as keyof typeof sections];
    const mark = MARKS.find((m) => m === raw);
    if (text) items[item] = { text, mark };
  }
  return items;
}
