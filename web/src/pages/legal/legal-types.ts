import type { Language } from '@/lib/i18n/language';

export type LegalLanguage = Language;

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
