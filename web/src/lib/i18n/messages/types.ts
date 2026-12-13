import type { en } from './en';

/** The shape of every dictionary: Spanish is typed with it, so a missing or extra key stops the build. */
export type Messages = typeof en;
