import type { Language } from '../language';
import { en } from './en';
import { es } from './es';
import type { Messages } from './types';

export type { Messages };
export const messages: Record<Language, Messages> = { en, es };
