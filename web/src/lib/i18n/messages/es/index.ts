import type { Messages } from '../types';
import { common } from './common';
import { nav } from './nav';
import { errors } from './errors';
import { home } from './home';
import { dashboard } from './dashboard';
import { pwa } from './pwa';
import { explore } from './explore';
import { trees } from './trees';
import { accounts } from './accounts';
import { transactions } from './transactions';
import { changeSets } from './changeSets';
import { banks } from './banks';
import { connectors } from './connectors';
import { rules } from './rules';
import { mcp } from './mcp';
import { members } from './members';
import { account } from './account';
import { admin } from './admin';
import { auth } from './auth';
import { notFound } from './notFound';
import { market } from './market';
import { cards } from './cards';

export const es: Messages = {
  common,
  nav,
  errors,
  home,
  dashboard,
  pwa,
  explore,
  trees,
  accounts,
  transactions,
  changeSets,
  banks,
  connectors,
  rules,
  mcp,
  members,
  account,
  admin,
  auth,
  notFound,
  market,
  cards
};
