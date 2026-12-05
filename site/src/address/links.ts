export const repoUrl = 'https://github.com/Nickelony/Stanza';

/** The address the Pages workflow publishes the site at, which a diagnostic's help link opens. */
export const siteUrl = 'https://nickelony.github.io/Stanza/';

/** The address of a file of the repository on GitHub, where every page lives. */
export const blobUrl = `${repoUrl}/blob/main`;

/** The address of the directory of the pages of every product, which the catalog writes as `docsMark`. */
const docsUrl = `${blobUrl}/docs/`;

/** What every link of a page carries; the catalog leaves it out and `expandLinks` writes it back. */
const external = ' target="_blank" rel="noopener"';

/** Stands for the address of the pages at the start of a link of the catalog. */
const docsMark = '~/';

/** The ID or name of the rule, or the key of the option, that the page at this address belongs to, or `undefined` for any other page. */
function selectedId(url: string): string | undefined {
	const path = url.startsWith(`${blobUrl}/`) ? url.slice(blobUrl.length + 1) : '';

	return (
		/^docs\/csharp\/rules\/(ZA\d{4})-[^/#]+\.md(?:#.*)?$/.exec(path)?.[1] ??
		/^docs\/markup\/rules\/(ZA\d{4})-[^/#]+\.md(?:#.*)?$/.exec(path)?.[1] ??
		/^docs\/csharp\/options\/(stanza_[a-z0-9_]+)\.md(?:#.*)?$/.exec(path)?.[1] ??
		/^docs\/js\/rules\/([a-z-]+)\.md(?:#.*)?$/.exec(path)?.[1] ??
		/^docs\/js\/stylelint\/rules\/([a-z-]+)\.md(?:#.*)?$/.exec(path)?.[1] ??
		/^docs\/python\/rules\/(ZA3\d{3})-[a-z-]+\.md(?:#.*)?$/.exec(path)?.[1]
	);
}

/** The attributes of a link in a page: it opens in a new tab, and a link to a rule or an option also selects it in place. */
export function pageLinkAttributes(url: string): string {
	const id = selectedId(url);
	return `${external}${id === undefined ? '' : ` data-select="${id}"`}`;
}

const fullAnchor = /<a href="([^"]*)" target="_blank" rel="noopener"(?: data-select="[^"]*")?>/g;
const compactAnchor = /<a href="([^"]*)">/g;

/**
 * Shortens each link of a page to its address, with the address of the pages replaced by a mark, because the catalog holds hundreds of them.
 * It fails on a link that `expandLinks` would not write back as it stood, so a link is never changed on the way.
 */
export function compactLinks(html: string): string {
	return html.replace(fullAnchor, (anchor, href: string) => {
		const compact = `<a href="${href.startsWith(docsUrl) ? docsMark + href.slice(docsUrl.length) : href}">`;

		if (expandLinks(compact) !== anchor) {
			throw new Error(`The link ${anchor} cannot be written in the compact form.`);
		}

		return compact;
	});
}

/** Writes the attributes back on each link that `compactLinks` shortened. */
export function expandLinks(html: string): string {
	if (!html.includes('<a href="')) {
		return html;
	}

	return html.replace(compactAnchor, (_anchor, href: string) => {
		const expanded = href.startsWith(docsMark) ? `${docsUrl}${href.slice(docsMark.length)}` : href;
		return `<a href="${expanded}"${pageLinkAttributes(expanded)}>`;
	});
}
