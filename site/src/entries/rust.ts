import { catalog, tokenCss } from 'virtual:stanza-catalog/rust';

import { rust } from '../languages/stanza.ts';

import { startPage } from './start.tsx';

startPage(rust, catalog, tokenCss);
