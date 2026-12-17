import { extname } from 'node:path';

import ts from 'typescript';

/**
 * Parses a source text and binds its names, so a tag can be traced to the import it came from.
 * Nothing else is checked, and no other file is read: the program holds the one file, without the standard library.
 */
export function createBindings(text, fileName) {
	const extension = extname(fileName ?? '') || '.ts';
	const virtualName = `/stanza-input${extension}`;
	const sourceFile = ts.createSourceFile(virtualName, text, ts.ScriptTarget.Latest, true);
	const options = { noLib: true, noResolve: true, allowJs: true, checkJs: false, target: ts.ScriptTarget.Latest, jsx: ts.JsxEmit.Preserve };

	const host = {
		getSourceFile: (name) => (name === virtualName ? sourceFile : undefined),
		getDefaultLibFileName: () => '/lib.d.ts',
		writeFile: () => {},
		getCurrentDirectory: () => '/',
		getCanonicalFileName: (name) => name,
		useCaseSensitiveFileNames: () => true,
		getNewLine: () => '\n',
		fileExists: (name) => name === virtualName,
		readFile: () => undefined,
	};

	let checker;

	return {
		sourceFile,

		get checker() {
			return (checker ??= ts.createProgram({ rootNames: [virtualName], options, host }).getTypeChecker());
		},
	};
}

/** A local type can share an import alias, but a local value competes with the imported tag. */
export function importedTag(identifier, checker) {
	const symbol = checker.getSymbolAtLocation(identifier);

	if (!symbol || symbol.flags & ts.SymbolFlags.Value) {
		return;
	}

	const declarations = symbol.declarations?.filter((node) => ts.isImportClause(node) || ts.isImportSpecifier(node));

	if (declarations?.length !== 1) {
		return;
	}

	const [declaration] = declarations;

	if (ts.isImportClause(declaration) && !declaration.isTypeOnly) {
		const module = declaration.parent.moduleSpecifier.text;

		if (module === '@emotion/styled' || module === 'styled-components') {
			return 'styled';
		}
	}

	if (!ts.isImportSpecifier(declaration) || declaration.isTypeOnly || declaration.parent.parent.isTypeOnly) {
		return;
	}

	const module = declaration.parent.parent.parent.moduleSpecifier.text;
	const name = (declaration.propertyName ?? declaration.name).text;

	if (module === '@emotion/react' || module === '@emotion/css') {
		if (name === 'css' || name === 'keyframes') {
			return name;
		}
	}

	if (module === 'styled-components' && ['css', 'styled', 'default', 'createGlobalStyle'].includes(name)) {
		return name === 'default' ? 'styled' : name;
	}

	if (module === '@emotion/styled' && name === 'default') {
		return 'styled';
	}
}
