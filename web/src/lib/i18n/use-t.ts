import { useSyncExternalStore } from 'react';
import { getLanguage, subscribeLanguage, type Language } from './language';
import { messages, type Messages } from './messages';

/** The current language; a component that reads it renders again when the person switches. */
export function useLanguage(): Language {
  return useSyncExternalStore(subscribeLanguage, getLanguage);
}

/** The dictionary of the current language: `t.nav.home`, `t.home.pending(3)`. Every component that shows text calls this. */
export function useT(): Messages {
  return messages[useLanguage()];
}

/** For code that runs outside a component (helpers called while rendering). Never keep the result in a module-level constant: it would freeze the language. */
export function currentMessages(): Messages {
  return messages[getLanguage()];
}
