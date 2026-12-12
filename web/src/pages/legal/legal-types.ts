export type LegalLanguage = 'en' | 'es';

export interface LegalSection {
  heading: string;
  paragraphs?: string[];
  items?: string[];
}

export interface LegalContent {
  title: string;
  updated: string;
  intro: string;
  sections: LegalSection[];
}

export type LegalDocumentContent = Record<LegalLanguage, LegalContent>;
