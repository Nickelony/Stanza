import { catalog, tokenCss } from 'virtual:stanza-catalog/lua';

import { lua } from '../languages/stanza.ts';

import { startPage } from './start.tsx';

startPage(lua, catalog, tokenCss);
